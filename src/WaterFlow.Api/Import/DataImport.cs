using System.Globalization;
using Microsoft.EntityFrameworkCore;
using WaterFlow.Api.Data;
using WaterFlow.Api.Readings;

namespace WaterFlow.Api.Import;

public static class DataImport
{
    public static async Task<ImportResult> PreviewAccountsAsync(
        WaterFlowDbContext db,
        Guid tenantId,
        string csv,
        CancellationToken cancellationToken) =>
        (await ProjectAccountsAsync(db, tenantId, csv, cancellationToken)).Result;

    public static Task<ImportResult> CommitAccountsAsync(
        WaterFlowDbContext db,
        Guid tenantId,
        string csv,
        CancellationToken cancellationToken) =>
        SaveAsync(db, () => ProjectAccountsAsync(db, tenantId, csv, cancellationToken), rows => db.Accounts.AddRange(rows), cancellationToken);

    public static async Task<ImportResult> PreviewServiceLocationsAsync(
        WaterFlowDbContext db,
        Guid tenantId,
        string csv,
        CancellationToken cancellationToken) =>
        (await ProjectServiceLocationsAsync(db, tenantId, csv, cancellationToken)).Result;

    public static Task<ImportResult> CommitServiceLocationsAsync(
        WaterFlowDbContext db,
        Guid tenantId,
        string csv,
        CancellationToken cancellationToken) =>
        SaveAsync(
            db,
            () => ProjectServiceLocationsAsync(db, tenantId, csv, cancellationToken),
            rows => db.ServiceLocations.AddRange(rows),
            cancellationToken);

    public static async Task<ImportResult> PreviewAccountServicesAsync(
        WaterFlowDbContext db,
        Guid tenantId,
        string csv,
        CancellationToken cancellationToken) =>
        (await ProjectAccountServicesAsync(db, tenantId, csv, cancellationToken)).Result;

    public static Task<ImportResult> CommitAccountServicesAsync(
        WaterFlowDbContext db,
        Guid tenantId,
        string csv,
        CancellationToken cancellationToken) =>
        SaveAsync(
            db,
            () => ProjectAccountServicesAsync(db, tenantId, csv, cancellationToken),
            rows => db.AccountServices.AddRange(rows),
            cancellationToken);

    public static async Task<ImportResult> PreviewMetersAsync(
        WaterFlowDbContext db,
        Guid tenantId,
        string csv,
        CancellationToken cancellationToken) =>
        (await ProjectMetersAsync(db, tenantId, csv, cancellationToken)).Result;

    public static Task<ImportResult> CommitMetersAsync(
        WaterFlowDbContext db,
        Guid tenantId,
        string csv,
        CancellationToken cancellationToken) =>
        SaveAsync(db, () => ProjectMetersAsync(db, tenantId, csv, cancellationToken), rows => db.Meters.AddRange(rows), cancellationToken);

    public static async Task<ImportResult> PreviewReadingsAsync(
        WaterFlowDbContext db,
        Guid tenantId,
        string csv,
        CancellationToken cancellationToken) =>
        (await ProjectReadingsAsync(db, tenantId, csv, cancellationToken)).Result;

    public static Task<ImportResult> CommitReadingsAsync(
        WaterFlowDbContext db,
        Guid tenantId,
        string csv,
        CancellationToken cancellationToken) =>
        SaveAsync(db, () => ProjectReadingsAsync(db, tenantId, csv, cancellationToken), rows => db.Readings.AddRange(rows), cancellationToken);

    private static async Task<ImportResult> SaveAsync<T>(
        WaterFlowDbContext db,
        Func<Task<Evaluated<T>>> project,
        Action<List<T>> add,
        CancellationToken cancellationToken)
    {
        var evaluated = await project();
        if (evaluated.Result.Errors.Count > 0 || evaluated.Rows.Count == 0)
            return evaluated.Result;

        add(evaluated.Rows);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            return FileProblem("The import was not saved because it conflicts with data already stored. Fix the file and upload it again.");
        }

        return evaluated.Result with { SavedRows = evaluated.Rows.Count };
    }

    private static async Task<Evaluated<Account>> ProjectAccountsAsync(
        WaterFlowDbContext db,
        Guid tenantId,
        string csv,
        CancellationToken cancellationToken)
    {
        if (!TryRead(csv, out var table, out var failure))
            return Evaluated<Account>.Fail(failure);

        var mapError = MapHeaders(table, out var map);
        if (mapError is not null)
            return Evaluated<Account>.Fail(mapError);

        var missing = MissingColumns(
            ("AccountNumber", Column(map, "AccountNumber")),
            ("Name", Column(map, "Name")),
            ("Status", Column(map, "Status")));
        if (missing is not null)
            return Evaluated<Account>.Fail(missing);

        var numberColumn = Column(map, "AccountNumber");
        var nameColumn = Column(map, "Name");
        var statusColumn = Column(map, "Status");
        var typeColumn = Column(map, "AccountType");
        var addressColumn = Column(map, "MailingAddress");
        var cityColumn = Column(map, "MailingCity");
        var stateColumn = Column(map, "MailingState");
        var zipColumn = Column(map, "MailingZip");
        var phoneColumn = Column(map, "Phone");
        var emailColumn = Column(map, "Email");
        var billingColumn = Column(map, "BillingPreference");
        var openedColumn = Column(map, "OpenedDate");
        var closedColumn = Column(map, "ClosedDate");

        var existing = new HashSet<string>(
            await db.Accounts.AsNoTracking().Select(account => account.AccountNumber).ToListAsync(cancellationToken),
            StringComparer.OrdinalIgnoreCase);
        var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var rows = new List<Account>();
        var errors = new List<ImportRowError>();

        foreach (var row in table.Rows)
        {
            var problems = new List<string>();
            var number = Cell(row, numberColumn);
            var name = Cell(row, nameColumn);
            var status = Cell(row, statusColumn);
            if (number.Length == 0)
                problems.Add("Account number is required.");
            if (name.Length == 0)
                problems.Add("Name is required.");
            if (status.Length == 0)
                problems.Add("Status is required.");

            var openedText = Cell(row, openedColumn);
            DateOnly? opened = null;
            if (openedText.Length > 0)
            {
                if (TryDate(openedText, out var parsedOpened))
                    opened = parsedOpened;
                else
                    problems.Add($"OpenedDate '{openedText}' is not a valid date. Use YYYY-MM-DD.");
            }

            var closedText = Cell(row, closedColumn);
            DateOnly? closed = null;
            if (closedText.Length > 0)
            {
                if (TryDate(closedText, out var parsedClosed))
                    closed = parsedClosed;
                else
                    problems.Add($"ClosedDate '{closedText}' is not a valid date. Use YYYY-MM-DD.");
            }

            if (number.Length > 0)
            {
                if (!seen.TryAdd(number, row.LineNumber))
                    problems.Add($"Account number {number} is already used on row {seen[number]}.");
                else if (existing.Contains(number))
                    problems.Add($"Account number {number} already exists.");
            }

            if (problems.Count > 0)
            {
                errors.Add(new ImportRowError(row.LineNumber, string.Join(' ', problems)));
                continue;
            }

            rows.Add(new Account
            {
                TenantId = tenantId,
                AccountNumber = number,
                Name = name,
                AccountType = NullIfEmpty(Cell(row, typeColumn)),
                MailingAddress = NullIfEmpty(Cell(row, addressColumn)),
                MailingCity = NullIfEmpty(Cell(row, cityColumn)),
                MailingState = NullIfEmpty(Cell(row, stateColumn)),
                MailingZip = NullIfEmpty(Cell(row, zipColumn)),
                Phone = NullIfEmpty(Cell(row, phoneColumn)),
                Email = NullIfEmpty(Cell(row, emailColumn)),
                BillingPreference = NullIfEmpty(Cell(row, billingColumn)),
                Status = status,
                OpenedDate = opened,
                ClosedDate = closed
            });
        }

        return new Evaluated<Account>(Preview(rows.Count, errors), rows);
    }

    private static async Task<Evaluated<ServiceLocation>> ProjectServiceLocationsAsync(
        WaterFlowDbContext db,
        Guid tenantId,
        string csv,
        CancellationToken cancellationToken)
    {
        if (!TryRead(csv, out var table, out var failure))
            return Evaluated<ServiceLocation>.Fail(failure);

        var mapError = MapHeaders(table, out var map);
        if (mapError is not null)
            return Evaluated<ServiceLocation>.Fail(mapError);

        var numberColumn = Column(map, "LocationNumber", "LocationCode");
        var missing = MissingColumns(
            ("LocationNumber", numberColumn),
            ("LocationType", Column(map, "LocationType")),
            ("Status", Column(map, "Status")));
        if (missing is not null)
            return Evaluated<ServiceLocation>.Fail(missing);

        var typeColumn = Column(map, "LocationType");
        var statusColumn = Column(map, "Status");
        var routeColumn = Column(map, "Route");
        var addressColumn = Column(map, "StreetAddress");
        var apnColumn = Column(map, "Apn");
        var cityColumn = Column(map, "City");
        var stateColumn = Column(map, "State");
        var zipColumn = Column(map, "ZipCode", "Zip");

        var existing = new HashSet<string>(
            await db.ServiceLocations.AsNoTracking().Select(location => location.LocationCode).ToListAsync(cancellationToken),
            StringComparer.OrdinalIgnoreCase);
        var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var rows = new List<ServiceLocation>();
        var errors = new List<ImportRowError>();

        foreach (var row in table.Rows)
        {
            var problems = new List<string>();
            var number = Cell(row, numberColumn);
            var locationType = Cell(row, typeColumn);
            var status = Cell(row, statusColumn);
            if (number.Length == 0)
                problems.Add("Location number is required.");
            if (locationType.Length == 0)
                problems.Add("Location type is required.");
            if (status.Length == 0)
                problems.Add("Status is required.");

            if (number.Length > 0)
            {
                if (!seen.TryAdd(number, row.LineNumber))
                    problems.Add($"Location number {number} is already used on row {seen[number]}.");
                else if (existing.Contains(number))
                    problems.Add($"Location number {number} already exists.");
            }

            if (problems.Count > 0)
            {
                errors.Add(new ImportRowError(row.LineNumber, string.Join(' ', problems)));
                continue;
            }

            rows.Add(new ServiceLocation
            {
                TenantId = tenantId,
                LocationCode = number,
                LocationType = locationType,
                Status = status,
                Route = NullIfEmpty(Cell(row, routeColumn)),
                StreetAddress = NullIfEmpty(Cell(row, addressColumn)),
                Apn = NullIfEmpty(Cell(row, apnColumn)),
                City = NullIfEmpty(Cell(row, cityColumn)),
                State = NullIfEmpty(Cell(row, stateColumn)),
                Zip = NullIfEmpty(Cell(row, zipColumn))
            });
        }

        return new Evaluated<ServiceLocation>(Preview(rows.Count, errors), rows);
    }

    private static async Task<Evaluated<AccountService>> ProjectAccountServicesAsync(
        WaterFlowDbContext db,
        Guid tenantId,
        string csv,
        CancellationToken cancellationToken)
    {
        if (!TryRead(csv, out var table, out var failure))
            return Evaluated<AccountService>.Fail(failure);

        var mapError = MapHeaders(table, out var map);
        if (mapError is not null)
            return Evaluated<AccountService>.Fail(mapError);

        var locationColumn = Column(map, "LocationNumber", "LocationCode");
        var accountColumn = Column(map, "AccountNumber");
        var startColumn = Column(map, "StartDate");
        var missing = MissingColumns(
            ("LocationNumber", locationColumn),
            ("AccountNumber", accountColumn),
            ("StartDate", startColumn));
        if (missing is not null)
            return Evaluated<AccountService>.Fail(missing);

        var readingColumn = Column(map, "StartReading");
        var accountRows = await db.Accounts.AsNoTracking()
            .Select(account => new { account.Id, account.AccountNumber })
            .ToListAsync(cancellationToken);
        var locationRows = await db.ServiceLocations.AsNoTracking()
            .Select(location => new { location.Id, location.LocationCode })
            .ToListAsync(cancellationToken);
        var accounts = KeyMap(accountRows.Select(row => (row.Id, row.AccountNumber)));
        var locations = KeyMap(locationRows.Select(row => (row.Id, row.LocationCode)));
        var openLocations = new HashSet<string>(
            await (
                from service in db.AccountServices.AsNoTracking()
                join location in db.ServiceLocations.AsNoTracking()
                    on service.ServiceLocationId equals location.Id
                where service.EndDate == null
                select location.LocationCode
            ).ToListAsync(cancellationToken),
            StringComparer.OrdinalIgnoreCase);

        var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var rows = new List<AccountService>();
        var errors = new List<ImportRowError>();

        foreach (var row in table.Rows)
        {
            var problems = new List<string>();
            var locationNumber = Cell(row, locationColumn);
            var accountNumber = Cell(row, accountColumn);
            var startText = Cell(row, startColumn);
            var readingText = Cell(row, readingColumn);

            long locationId = 0;
            if (locationNumber.Length == 0)
                problems.Add("Location number is required.");
            else if (!locations.TryGetValue(locationNumber, out locationId))
                problems.Add($"Location number {locationNumber} was not found.");
            else if (!seen.TryAdd(locationNumber, row.LineNumber))
                problems.Add($"Location number {locationNumber} is already used on row {seen[locationNumber]}.");
            else if (openLocations.Contains(locationNumber))
                problems.Add($"Location number {locationNumber} already has an account service.");

            long accountId = 0;
            if (accountNumber.Length == 0)
                problems.Add("Account number is required.");
            else if (!accounts.TryGetValue(accountNumber, out accountId))
                problems.Add($"Account number {accountNumber} was not found.");

            DateOnly startDate = default;
            if (startText.Length == 0)
                problems.Add("StartDate is required.");
            else if (!TryDate(startText, out startDate))
                problems.Add($"StartDate '{startText}' is not a valid date. Use YYYY-MM-DD.");

            decimal? startReading = null;
            if (readingText.Length > 0)
            {
                if (TryDecimal(readingText, out var parsedReading))
                    startReading = parsedReading;
                else
                    problems.Add($"StartReading '{readingText}' is not a number.");
            }

            if (problems.Count > 0)
            {
                errors.Add(new ImportRowError(row.LineNumber, string.Join(' ', problems)));
                continue;
            }

            rows.Add(new AccountService
            {
                TenantId = tenantId,
                ServiceLocationId = locationId,
                AccountId = accountId,
                StartDate = startDate,
                StartReading = startReading
            });
        }

        return new Evaluated<AccountService>(Preview(rows.Count, errors), rows);
    }

    private static async Task<Evaluated<Meter>> ProjectMetersAsync(
        WaterFlowDbContext db,
        Guid tenantId,
        string csv,
        CancellationToken cancellationToken)
    {
        if (!TryRead(csv, out var table, out var failure))
            return Evaluated<Meter>.Fail(failure);

        var mapError = MapHeaders(table, out var map);
        if (mapError is not null)
            return Evaluated<Meter>.Fail(mapError);

        var serialColumn = Column(map, "SerialNo");
        var makeColumn = Column(map, "Make");
        var statusColumn = Column(map, "Status");
        var digitsColumn = Column(map, "RegisterDigits");
        var unitColumn = Column(map, "Unit");
        var multiplierColumn = Column(map, "Multiplier");
        var locationColumn = Column(map, "LocationNumber", "LocationCode");
        var installDateColumn = Column(map, "InstallDate");
        var installReadingColumn = Column(map, "InstallReading");
        var missing = MissingColumns(
            ("SerialNo", serialColumn),
            ("Make", makeColumn),
            ("RegisterDigits", digitsColumn),
            ("Unit", unitColumn),
            ("Multiplier", multiplierColumn),
            ("Status", statusColumn),
            ("LocationNumber", locationColumn),
            ("InstallDate", installDateColumn),
            ("InstallReading", installReadingColumn));
        if (missing is not null)
            return Evaluated<Meter>.Fail(missing);

        var modelColumn = Column(map, "Model");
        var sizeColumn = Column(map, "Size");
        var typeColumn = Column(map, "Type");
        var purchaseColumn = Column(map, "PurchaseDate");

        var existingMeters = await db.Meters.AsNoTracking()
            .Select(meter => new { meter.Make, meter.SerialNoNormalized })
            .ToListAsync(cancellationToken);
        var existingKeys = new HashSet<string>(
            existingMeters.Select(meter => MeterKey(meter.Make, meter.SerialNoNormalized)),
            StringComparer.OrdinalIgnoreCase);
        var locations = KeyMap(
            (await db.ServiceLocations.AsNoTracking()
                .Select(location => new { location.Id, location.LocationCode })
                .ToListAsync(cancellationToken))
            .Select(location => (location.Id, location.LocationCode)));
        var installedLocations = new HashSet<string>(
            await (
                from installation in db.MeterInstallations.AsNoTracking()
                join location in db.ServiceLocations.AsNoTracking()
                    on installation.ServiceLocationId equals location.Id
                where installation.EndAt == null
                select location.LocationCode
            ).ToListAsync(cancellationToken),
            StringComparer.OrdinalIgnoreCase);

        var seenMeters = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var seenLocations = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var rows = new List<Meter>();
        var errors = new List<ImportRowError>();

        foreach (var row in table.Rows)
        {
            var problems = new List<string>();
            var serial = Cell(row, serialColumn);
            var make = Cell(row, makeColumn);
            var statusText = Cell(row, statusColumn);
            var digitsText = Cell(row, digitsColumn);
            var unitText = Cell(row, unitColumn);
            var multiplierText = Cell(row, multiplierColumn);
            var locationNumber = Cell(row, locationColumn);
            var installDateText = Cell(row, installDateColumn);
            var installReadingText = Cell(row, installReadingColumn);
            var purchaseText = Cell(row, purchaseColumn);

            if (serial.Length == 0)
                problems.Add("Serial number is required.");
            if (make.Length == 0)
                problems.Add("Make is required.");

            var normalized = NormalizeSerial(serial);
            if (serial.Length > 0 && make.Length > 0)
            {
                var key = MeterKey(make, normalized);
                if (!seenMeters.TryAdd(key, row.LineNumber))
                    problems.Add($"Serial number {serial} for {make} is already used on row {seenMeters[key]}.");
                else if (existingKeys.Contains(key))
                    problems.Add($"Serial number {serial} for {make} already exists.");
            }

            int? registerDigits = null;
            if (digitsText.Length == 0)
                problems.Add("RegisterDigits is required.");
            else if (!int.TryParse(digitsText, NumberStyles.None, CultureInfo.InvariantCulture, out var digits) || digits < 1)
                problems.Add($"RegisterDigits '{digitsText}' is not a whole number greater than zero.");
            else
                registerDigits = digits;

            string? unit = null;
            if (unitText.Length == 0)
                problems.Add("Unit is required.");
            else if (!Units.TryGetValue(unitText, out unit))
                problems.Add("Unit must be gallons, cubic feet, or hundred cubic feet.");

            decimal? multiplier = null;
            if (multiplierText.Length == 0)
                problems.Add("Multiplier is required.");
            else if (!TryDecimal(multiplierText, out var parsedMultiplier) || parsedMultiplier <= 0)
                problems.Add($"Multiplier '{multiplierText}' is not a number greater than zero.");
            else
                multiplier = parsedMultiplier;

            DateOnly? purchaseDate = null;
            if (purchaseText.Length > 0)
            {
                if (PacificClock.TryDate(purchaseText, out var parsedPurchase))
                    purchaseDate = parsedPurchase;
                else
                    problems.Add($"PurchaseDate '{purchaseText}' is not a valid date. Use YYYY-MM-DD or M/D/YYYY.");
            }

            if (statusText.Length == 0)
                problems.Add("Status is required.");

            var installed = statusText.Equals("installed", StringComparison.OrdinalIgnoreCase);
            var status = installed
                ? "installed"
                : statusText.Equals("in stock", StringComparison.OrdinalIgnoreCase)
                    ? "in stock"
                    : statusText;

            long locationId = 0;
            DateOnly installDate = default;
            decimal? installReading = null;
            if (installed)
            {
                if (locationNumber.Length == 0)
                    problems.Add("Location number is required for an installed meter.");
                else if (!locations.TryGetValue(locationNumber, out locationId))
                    problems.Add($"Location number {locationNumber} was not found.");
                else if (!seenLocations.TryAdd(locationNumber, row.LineNumber))
                    problems.Add($"Location number {locationNumber} is already used on row {seenLocations[locationNumber]}.");
                else if (installedLocations.Contains(locationNumber))
                    problems.Add($"Location number {locationNumber} already has a meter installed.");

                if (installDateText.Length == 0)
                    problems.Add("InstallDate is required for an installed meter.");
                else if (!PacificClock.TryDate(installDateText, out installDate))
                    problems.Add($"InstallDate '{installDateText}' is not a valid date. Use YYYY-MM-DD or M/D/YYYY.");

                if (installReadingText.Length == 0)
                    problems.Add("InstallReading is required for an installed meter.");
                else if (!TryDecimal(installReadingText, out var parsedReading) || parsedReading < 0)
                    problems.Add($"InstallReading '{installReadingText}' is not a number zero or greater.");
                else
                    installReading = parsedReading;
            }

            if (problems.Count > 0)
            {
                errors.Add(new ImportRowError(row.LineNumber, string.Join(' ', problems)));
                continue;
            }

            var meter = new Meter
            {
                TenantId = tenantId,
                Make = make,
                Model = NullIfEmpty(Cell(row, modelColumn)),
                Size = NullIfEmpty(Cell(row, sizeColumn)),
                Type = NullIfEmpty(Cell(row, typeColumn)),
                SerialNo = serial,
                SerialNoNormalized = normalized,
                RegisterDigits = registerDigits,
                Unit = unit,
                Multiplier = multiplier,
                Status = status,
                PurchaseDate = purchaseDate
            };
            if (installed)
            {
                meter.Installations.Add(new MeterInstallation
                {
                    TenantId = tenantId,
                    ServiceLocationId = locationId,
                    StartAt = PacificClock.MidnightUtc(installDate),
                    InstallReading = installReading
                });
            }

            rows.Add(meter);
        }

        return new Evaluated<Meter>(Preview(rows.Count, errors), rows);
    }

    private static async Task<Evaluated<Reading>> ProjectReadingsAsync(
        WaterFlowDbContext db,
        Guid tenantId,
        string csv,
        CancellationToken cancellationToken)
    {
        if (!TryRead(csv, out var table, out var failure))
            return Evaluated<Reading>.Fail(failure);

        var mapError = MapHeaders(table, out var map);
        if (mapError is not null)
            return Evaluated<Reading>.Fail(mapError);

        var locationColumn = Column(map, "LocationNumber", "LocationCode");
        var dateColumn = Column(map, "ReadDate");
        var registerColumn = Column(map, "RegisterValue");
        var missing = MissingColumns(
            ("LocationNumber", locationColumn),
            ("ReadDate", dateColumn),
            ("RegisterValue", registerColumn));
        if (missing is not null)
            return Evaluated<Reading>.Fail(missing);

        var unitColumn = Column(map, "Unit");
        var readTypeColumn = Column(map, "ReadType");
        var sourceColumn = Column(map, "Source");
        var statusColumn = Column(map, "Status");
        var noteColumn = Column(map, "ReaderNote");

        var locationRows = await db.ServiceLocations.AsNoTracking()
            .Select(location => new { location.Id, location.LocationCode })
            .ToListAsync(cancellationToken);
        var locations = KeyMap(locationRows.Select(row => (row.Id, row.LocationCode)));
        var spans = await db.MeterInstallations.AsNoTracking()
            .Select(installation => new MeterSpan(
                installation.MeterId,
                installation.ServiceLocationId,
                installation.ServiceLocation.LocationCode,
                installation.Meter.SerialNo,
                installation.StartAt,
                installation.EndAt,
                installation.Meter.Unit,
                installation.Meter.Multiplier,
                installation.Meter.RegisterDigits,
                installation.InstallReading))
            .ToListAsync(cancellationToken);
        var byLocation = new Dictionary<string, List<MeterSpan>>(StringComparer.OrdinalIgnoreCase);
        foreach (var span in spans)
        {
            if (!byLocation.TryGetValue(span.LocationCode, out var list))
            {
                list = [];
                byLocation[span.LocationCode] = list;
            }

            list.Add(span);
        }

        var stored = await db.Readings.AsNoTracking()
            .Select(reading => new { reading.ServiceLocationId, reading.ReadAt })
            .ToListAsync(cancellationToken);
        var existing = new HashSet<(long LocationId, DateTimeOffset ReadAt)>(
            stored.Select(reading => (reading.ServiceLocationId, reading.ReadAt)));

        var enteredAt = DateTimeOffset.UtcNow;
        var batchId = Guid.NewGuid().ToString("N");
        var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var rows = new List<Reading>();
        var errors = new List<ImportRowError>();

        foreach (var row in table.Rows)
        {
            var problems = new List<string>();
            var locationNumber = Cell(row, locationColumn);
            var dateText = Cell(row, dateColumn);
            var registerText = Cell(row, registerColumn);
            var unitText = Cell(row, unitColumn);
            var readTypeText = Cell(row, readTypeColumn);
            var sourceText = Cell(row, sourceColumn);
            var statusText = Cell(row, statusColumn);

            long locationId = 0;
            if (locationNumber.Length == 0)
                problems.Add("Location number is required.");
            else if (!locations.TryGetValue(locationNumber, out locationId))
                problems.Add($"Location number {locationNumber} was not found.");

            var dateOk = false;
            DateOnly readDate = default;
            if (dateText.Length == 0)
                problems.Add("ReadDate is required.");
            else if (!PacificClock.TryDate(dateText, out readDate))
                problems.Add($"ReadDate '{dateText}' is not a valid date. Use YYYY-MM-DD or M/D/YYYY.");
            else
                dateOk = true;

            decimal register = 0;
            if (registerText.Length == 0)
                problems.Add("Register value is required.");
            else if (!TryDecimal(registerText, out register) || register < 0)
                problems.Add($"RegisterValue '{registerText}' is not a number zero or greater.");

            List<MeterSpan>? installed = null;
            if (locationNumber.Length > 0 && locationId > 0 && !byLocation.TryGetValue(locationNumber, out installed))
                problems.Add($"Location number {locationNumber} has no meter.");

            MeterSpan? meter = null;
            DateTimeOffset readAt = default;
            if (installed is not null && dateOk)
            {
                readAt = PacificClock.MidnightUtc(readDate);
                meter = MeterSpanPicker.Pick(installed, readAt);
                if (meter is null)
                    problems.Add($"Location number {locationNumber} had no meter installed on {PacificClock.DayText(readDate)}.");
            }

            if (locationId > 0 && dateOk)
            {
                var day = PacificClock.DayText(readDate);
                var key = locationNumber.Trim() + "\u001f" + day;
                if (!seen.TryAdd(key, row.LineNumber))
                    problems.Add($"Location number {locationNumber} on {day} is already used on row {seen[key]}.");
                else if (readAt != default && existing.Contains((locationId, readAt)))
                    problems.Add($"Location number {locationNumber} already has a reading on {day}.");
            }

            string? unit = null;
            if (unitText.Length == 0)
            {
                unit = meter?.Unit;
                if (meter is not null && string.IsNullOrWhiteSpace(unit))
                    problems.Add("Unit is required.");
            }
            else if (!Units.TryGetValue(unitText, out unit))
            {
                problems.Add("Unit must be gallons, cubic feet, or hundred cubic feet.");
            }

            if (problems.Count > 0 || meter is null)
            {
                if (problems.Count > 0)
                    errors.Add(new ImportRowError(row.LineNumber, string.Join(' ', problems)));
                continue;
            }

            var readType = readTypeText.Length == 0 ? "regular" : readTypeText;
            rows.Add(new Reading
            {
                TenantId = tenantId,
                ServiceLocationId = locationId,
                MeterId = meter.MeterId,
                ReadAt = readAt,
                RegisterValue = register,
                Unit = unit,
                Multiplier = meter.Multiplier,
                Source = sourceText.Length == 0 ? "import" : sourceText,
                ReadType = readType,
                EnteredAt = enteredAt,
                ReaderNote = NullIfEmpty(Cell(row, noteColumn)),
                Status = statusText.Length == 0 ? "valid" : statusText,
                Estimated = readType.Equals("estimated", StringComparison.OrdinalIgnoreCase),
                ImportBatchId = batchId
            });
        }

        return new Evaluated<Reading>(Preview(rows.Count, errors), rows);
    }

    private static Dictionary<string, long> KeyMap(IEnumerable<(long Id, string Key)> pairs)
    {
        var map = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in pairs)
            map.TryAdd(pair.Key, pair.Id);
        return map;
    }

    private static bool TryRead(string csv, out CsvTable table, out ImportResult failure)
    {
        try
        {
            table = CsvReader.Parse(csv);
        }
        catch (FormatException exception)
        {
            table = new CsvTable([], []);
            failure = FileProblem(exception.Message);
            return false;
        }

        if (table.Headers.Count == 0)
        {
            failure = FileProblem("The file has no header row.");
            return false;
        }

        if (table.Rows.Count == 0)
        {
            failure = FileProblem("The file has no data rows.");
            return false;
        }

        failure = FileProblem("");
        return true;
    }

    private static ImportResult? MapHeaders(CsvTable table, out Dictionary<string, int> map)
    {
        map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < table.Headers.Count; index++)
        {
            var header = table.Headers[index].Trim();
            if (header.Length == 0)
                continue;
            if (!map.TryAdd(header, index))
                return FileProblem($"The file has two {header} columns.");
        }

        return null;
    }

    private static int? Column(IReadOnlyDictionary<string, int> map, params string[] names)
    {
        foreach (var name in names)
        {
            if (map.TryGetValue(name, out var index))
                return index;
        }

        return null;
    }

    private static ImportResult? MissingColumns(params (string Label, int? Index)[] columns)
    {
        var missing = columns.Where(column => column.Index is null).Select(column => column.Label).ToList();
        if (missing.Count == 0)
            return null;

        var list = missing.Count == 1
            ? missing[0]
            : string.Join(", ", missing.Take(missing.Count - 1)) + " and " + missing[^1];
        var noun = missing.Count == 1 ? "column" : "columns";
        return FileProblem($"The file is missing the {list} {noun}.");
    }

    private static string Cell(CsvRow row, int? index)
    {
        if (index is null || index.Value < 0 || index.Value >= row.Cells.Count)
            return "";
        return row.Cells[index.Value].Trim();
    }

    private static string? NullIfEmpty(string value) => value.Length == 0 ? null : value;

    private static readonly Dictionary<string, string> Units = new(StringComparer.OrdinalIgnoreCase)
    {
        ["gallons"] = "gallons",
        ["cubic feet"] = "cubic feet",
        ["hundred cubic feet"] = "hundred cubic feet"
    };

    private static string NormalizeSerial(string serial) =>
        string.Concat(serial.Trim().Where(character => !char.IsWhiteSpace(character))).ToUpperInvariant();

    private static string MeterKey(string make, string serialNormalized) =>
        make.Trim().ToUpperInvariant() + "\u001f" + serialNormalized;

    private static bool TryDate(string text, out DateOnly value) =>
        DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out value);

    private static bool TryDecimal(string text, out decimal value) =>
        decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out value);

    private static ImportResult Preview(int goodRows, List<ImportRowError> errors) =>
        new(goodRows, errors.Count, 0, errors);

    private static ImportResult FileProblem(string message) =>
        new(0, 1, 0, [new ImportRowError(1, message)]);

    private sealed record Evaluated<T>(ImportResult Result, List<T> Rows)
    {
        public static Evaluated<T> Fail(ImportResult result) => new(result, []);
    }
}
