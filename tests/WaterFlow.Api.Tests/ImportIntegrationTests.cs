using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using WaterFlow.Api.Auth;
using WaterFlow.Api.Data;
using WaterFlow.Api.Identity;
using WaterFlow.Api.Import;

namespace WaterFlow.Api.Tests;

public class ImportIntegrationTests : IClassFixture<WaterFlowApiFactory>
{
    private const string Password = "Test-pass-1";

    private const string AccountHeader =
        "AccountNumber,Name,AccountType,MailingAddress,MailingCity,MailingState,MailingZip,Phone,Email,BillingPreference,Status,OpenedDate,ClosedDate";

    private const string LocationHeader =
        "Route,LocationNumber,StreetAddress,Apn,City,State,ZipCode,LocationType,Status";

    private const string ServiceHeader =
        "LocationNumber,AccountNumber,StartDate,StartReading";

    private const string MeterHeader =
        "SerialNo,Make,Model,Size,Type,RegisterDigits,Unit,Multiplier,Status,PurchaseDate,LocationNumber,InstallDate,InstallReading";

    private const string ReadingHeader =
        "LocationNumber,ReadDate,RegisterValue,Unit,ReadType,Source,Status,Marker,ReaderNote";

    private readonly WaterFlowApiFactory _factory;
    private readonly HttpClient _client;
    private readonly TokenHosts _hosts = new();

    public ImportIntegrationTests(WaterFlowApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task PreviewAccounts_DoesNotSave()
    {
        var (tenantId, token) = await SignInAsync();

        var response = await UploadAsync(token, "/imports/accounts/preview", AccountRow("NA-1", "Ada"));
        var result = await ReadResultAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, result.GoodRows);
        Assert.Equal(0, result.ErrorRows);
        Assert.Equal(0, result.SavedRows);
        Assert.Equal(0, await CountAsync<Account>(tenantId));
    }

    [Fact]
    public async Task CommitAccounts_WithOneInvalidRow_SavesNothing()
    {
        var (tenantId, token) = await SignInAsync();
        var csv = AccountHeader + "\n"
            + "NA-1,\"Doe, Ada\",,1 Main,Gilroy,California,95020,,,,Active,2027-01-01,\n"
            + "\n"
            + "NA-2,,,,,,,,,,,,\n";

        var preview = await UploadAsync(token, "/imports/accounts/preview", csv);
        var previewResult = await ReadResultAsync(preview);
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        Assert.Equal(1, previewResult.GoodRows);
        Assert.Equal(1, previewResult.ErrorRows);
        var error = Assert.Single(previewResult.Errors);
        Assert.Equal(4, error.Row);
        Assert.Contains("Name is required.", error.Message, StringComparison.Ordinal);
        Assert.Contains("Status is required.", error.Message, StringComparison.Ordinal);

        var commit = await UploadAsync(token, "/imports/accounts", csv);
        var commitResult = await ReadResultAsync(commit);

        Assert.Equal(HttpStatusCode.BadRequest, commit.StatusCode);
        Assert.Equal(0, commitResult.SavedRows);
        Assert.Equal(0, await CountAsync<Account>(tenantId));
    }

    [Fact]
    public async Task CommitAccounts_SavesMappedFields()
    {
        var (tenantId, token) = await SignInAsync();
        var csv = AccountHeader + "\nNA-1,\"Doe, Ada\",residential,1 Main,Gilroy,California,95020,555-0100,ada@example.com,email,Active,2027-01-01,\n";

        var response = await UploadAsync(token, "/imports/accounts", csv);
        var result = await ReadResultAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, result.SavedRows);
        Assert.Empty(result.Errors);

        var account = await FindAccountAsync(tenantId, "NA-1");
        Assert.Equal("Doe, Ada", account.Name);
        Assert.Equal("residential", account.AccountType);
        Assert.Equal("1 Main", account.MailingAddress);
        Assert.Equal("Gilroy", account.MailingCity);
        Assert.Equal("California", account.MailingState);
        Assert.Equal("95020", account.MailingZip);
        Assert.Equal("555-0100", account.Phone);
        Assert.Equal("ada@example.com", account.Email);
        Assert.Equal("email", account.BillingPreference);
        Assert.Equal("Active", account.Status);
        Assert.Equal(new DateOnly(2027, 1, 1), account.OpenedDate);
        Assert.Null(account.ClosedDate);
        Assert.Equal(tenantId, account.TenantId);
        Assert.NotEqual(default, account.CreatedAt);
        Assert.Equal(0, await CountAsync<Account>(Guid.NewGuid()));
    }

    [Fact]
    public async Task CommitAccounts_WhenNumberAlreadyExists_SavesNothing()
    {
        var (tenantId, token) = await SignInAsync();
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(token, "/imports/accounts", AccountRow("NA-1", "Ada"))).StatusCode);

        var second = AccountHeader + "\nNA-1,Ada Again,,,,,,,,,Active,,\nNA-2,Bea,,,,,,,,,Active,,\n";

        var response = await UploadAsync(token, "/imports/accounts", second);
        var result = await ReadResultAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, result.SavedRows);
        Assert.Contains(result.Errors, error => error.Row == 2 && error.Message.Contains("already exists", StringComparison.Ordinal));
        Assert.Equal(1, await CountAsync<Account>(tenantId));
        Assert.Equal("Ada", (await FindAccountAsync(tenantId, "NA-1")).Name);
    }

    [Fact]
    public async Task CommitAccounts_WhenSameRowsExist_SkipsMatchedAndSavesNew()
    {
        var (tenantId, token) = await SignInAsync();
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(token, "/imports/accounts", AccountRow("NA-1", "Ada"))).StatusCode);

        var csv = AccountHeader + "\nNA-1,Ada,,,,,,,,,Active,,\nNA-2,Bea,,,,,,,,,Active,,\n";
        var preview = await UploadAsync(token, "/imports/accounts/preview", csv);
        var previewResult = await ReadResultAsync(preview);
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        Assert.Equal(1, previewResult.NewRows);
        Assert.Equal(1, previewResult.MatchedRows);
        Assert.Equal(0, previewResult.ConflictRows);
        Assert.Equal(0, previewResult.ErrorRows);

        var response = await UploadAsync(token, "/imports/accounts", csv);
        var result = await ReadResultAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, result.SavedRows);
        Assert.Equal(2, await CountAsync<Account>(tenantId));
        Assert.Equal("Ada", (await FindAccountAsync(tenantId, "NA-1")).Name);
        Assert.Equal("Bea", (await FindAccountAsync(tenantId, "NA-2")).Name);
    }

    [Fact]
    public async Task CommitServiceLocations_BeforeAccounts_SavesMappedFields()
    {
        var (tenantId, token) = await SignInAsync();
        var csv = LocationHeader + "\n1,LOC-001,9502 SUGAR BABE DR,835-28-016,Gilroy,California,95020,house,Active\n";

        var response = await UploadAsync(token, "/imports/service-locations", csv);
        var result = await ReadResultAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, result.SavedRows);
        Assert.Equal(0, await CountAsync<Account>(tenantId));

        await using var scope = _factory.Services.CreateAsyncScope();
        var current = scope.ServiceProvider.GetRequiredService<CurrentTenant>();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        current.Id = tenantId;
        var location = await db.ServiceLocations.SingleAsync();
        Assert.Equal("LOC-001", location.LocationCode);
        Assert.Equal("1", location.Route);
        Assert.Equal("9502 SUGAR BABE DR", location.StreetAddress);
        Assert.Equal("835-28-016", location.Apn);
        Assert.Equal("Gilroy", location.City);
        Assert.Equal("California", location.State);
        Assert.Equal("95020", location.Zip);
        Assert.Equal("house", location.LocationType);
        Assert.Equal("Active", location.Status);
    }

    [Fact]
    public async Task CommitAccountServices_BeforeParents_ListsEachMissingRowAndSavesNothing()
    {
        var (tenantId, token) = await SignInAsync();
        var csv = ServiceHeader + "\nLOC-001,NA-0001,2027-01-01,\nLOC-002,NA-0002,not-a-date,\n";

        var response = await UploadAsync(token, "/imports/account-services", csv);
        var result = await ReadResultAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, result.GoodRows);
        Assert.Equal(2, result.ErrorRows);
        Assert.Equal(0, result.SavedRows);
        Assert.Equal(2, result.Errors[0].Row);
        Assert.Contains("Location number LOC-001 was not found.", result.Errors[0].Message, StringComparison.Ordinal);
        Assert.Contains("Account number NA-0001 was not found.", result.Errors[0].Message, StringComparison.Ordinal);
        Assert.Equal(3, result.Errors[1].Row);
        Assert.Contains("Location number LOC-002 was not found.", result.Errors[1].Message, StringComparison.Ordinal);
        Assert.Contains("Account number NA-0002 was not found.", result.Errors[1].Message, StringComparison.Ordinal);
        Assert.Contains("StartDate 'not-a-date' is not a valid date.", result.Errors[1].Message, StringComparison.Ordinal);
        Assert.Equal(0, await CountAsync<AccountService>(tenantId));
    }

    [Fact]
    public async Task CommitAccountServices_WithOneBadRow_SavesNothing()
    {
        var (tenantId, token) = await SignInAsync();
        await SaveParentsAsync(token);

        var csv = ServiceHeader + "\nLOC-001,NA-0001,2027-01-01,\nLOC-404,NA-0001,2027-01-01,\nLOC-001,NA-404,2027-01-01,nope\n";
        var response = await UploadAsync(token, "/imports/account-services", csv);
        var result = await ReadResultAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(1, result.GoodRows);
        Assert.Equal(2, result.ErrorRows);
        Assert.Equal(0, result.SavedRows);
        Assert.Contains(result.Errors, error => error.Row == 3 && error.Message.Contains("Location number LOC-404 was not found.", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error =>
            error.Row == 4
            && error.Message.Contains("Location number LOC-001 is already used on row 2.", StringComparison.Ordinal)
            && error.Message.Contains("Account number NA-404 was not found.", StringComparison.Ordinal)
            && error.Message.Contains("StartReading 'nope' is not a number.", StringComparison.Ordinal));
        Assert.Equal(0, await CountAsync<AccountService>(tenantId));
        Assert.Equal(1, await CountAsync<Account>(tenantId));
        Assert.Equal(2, await CountAsync<ServiceLocation>(tenantId));
    }

    [Fact]
    public async Task CommitAccountServices_AfterAccountsAndLocations_LinksThem()
    {
        var (tenantId, token) = await SignInAsync();
        await SaveParentsAsync(token);
        var csv = ServiceHeader + "\nLOC-001,NA-0001,2027-01-01,\nLOC-002,NA-0001,2027-01-01,12.5\n";

        var preview = await UploadAsync(token, "/imports/account-services/preview", csv);
        var previewResult = await ReadResultAsync(preview);
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        Assert.Equal(2, previewResult.GoodRows);
        Assert.Equal(0, previewResult.SavedRows);
        Assert.Equal(0, await CountAsync<AccountService>(tenantId));

        var response = await UploadAsync(token, "/imports/account-services", csv);
        var result = await ReadResultAsync(response);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, result.SavedRows);

        await using var scope = _factory.Services.CreateAsyncScope();
        var current = scope.ServiceProvider.GetRequiredService<CurrentTenant>();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        current.Id = tenantId;
        var account = await db.Accounts.SingleAsync(item => item.AccountNumber == "NA-0001");
        var firstLocation = await db.ServiceLocations.SingleAsync(item => item.LocationCode == "LOC-001");
        var secondLocation = await db.ServiceLocations.SingleAsync(item => item.LocationCode == "LOC-002");
        var services = await db.AccountServices.OrderBy(item => item.ServiceLocationId).ToListAsync();
        Assert.Equal(2, services.Count);
        var atFirst = services.Single(item => item.ServiceLocationId == firstLocation.Id);
        Assert.Equal(account.Id, atFirst.AccountId);
        Assert.Equal(new DateOnly(2027, 1, 1), atFirst.StartDate);
        Assert.Null(atFirst.StartReading);
        var atSecond = services.Single(item => item.ServiceLocationId == secondLocation.Id);
        Assert.Equal(12.5m, atSecond.StartReading);

        var status = await StatusAsync(token);
        Assert.Equal(1, status.AccountCount);
        Assert.Equal(2, status.ServiceLocationCount);
        Assert.Equal(2, status.AccountServiceCount);
    }

    [Fact]
    public async Task CommitAccountServices_WhenLocationAlreadyLinked_SavesNothing()
    {
        var (tenantId, token) = await SignInAsync();
        await SaveParentsAsync(token);
        var first = ServiceHeader + "\nLOC-001,NA-0001,2027-01-01,\n";
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(token, "/imports/account-services", first)).StatusCode);

        var second = ServiceHeader + "\nLOC-001,NA-0001,2027-02-01,\nLOC-002,NA-0001,2027-02-01,\n";
        var response = await UploadAsync(token, "/imports/account-services", second);
        var result = await ReadResultAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, result.SavedRows);
        Assert.Contains(result.Errors, error => error.Row == 2 && error.Message.Contains("already has an account service", StringComparison.Ordinal));
        Assert.Equal(1, await CountAsync<AccountService>(tenantId));
    }

    [Fact]
    public async Task Import_RequiresAWriter()
    {
        var anonymous = await _client.PostAsync("/imports/accounts/preview", new StringContent(""));
        Assert.Equal(HttpStatusCode.Unauthorized, anonymous.StatusCode);

        var (_, token) = await SignInAsync(MemberRole.Homeowner);
        var response = await UploadAsync(token, "/imports/accounts/preview", AccountRow("NA-1", "Ada"));
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task PreviewAccounts_MissingFile_ReturnsFileRequired()
    {
        var (_, token) = await SignInAsync();
        var request = TestLogin.Authorized(token, HttpMethod.Post, "/imports/accounts/preview", _hosts);
        request.Content = new MultipartFormDataContent();

        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("file_required", await ReadErrorAsync(response));
    }

    [Fact]
    public async Task PreviewMeters_DoesNotSave()
    {
        var (tenantId, token) = await SignInAsync();
        await SaveLocationAsync(token, "LOC-076");

        var response = await UploadAsync(token, "/imports/meters/preview", MeterFile(
            "EX-10076,Zenner,ZSUR,2 in,ultrasonic,6,gallons,10,installed,,LOC-076,1/1/2027,0"));
        var result = await ReadResultAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, result.GoodRows);
        Assert.Equal(0, result.ErrorRows);
        Assert.Equal(0, result.SavedRows);
        Assert.Equal(0, await CountAsync<Meter>(tenantId));
        Assert.Equal(0, await CountAsync<MeterInstallation>(tenantId));
    }

    [Fact]
    public async Task CommitMeters_BeforeLocations_ListsTheMissingLocationAndSavesNothing()
    {
        var (tenantId, token) = await SignInAsync();
        var csv = MeterFile(
            "EX-10001,Zenner,ZSUR,5/8 x 3/4 in,ultrasonic,7,gallons,1,installed,,LOC-001,2027-01-01,0",
            "EX-19001,Zenner,ZSUR,5/8 x 3/4 in,ultrasonic,7,gallons,1,in stock,,,,");

        var response = await UploadAsync(token, "/imports/meters", csv);
        var result = await ReadResultAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(1, result.GoodRows);
        Assert.Equal(1, result.ErrorRows);
        Assert.Equal(0, result.SavedRows);
        Assert.Equal(2, result.Errors[0].Row);
        Assert.Contains("Location number LOC-001 was not found.", result.Errors[0].Message, StringComparison.Ordinal);
        Assert.Equal(0, await CountAsync<Meter>(tenantId));
        Assert.Equal(0, await CountAsync<MeterInstallation>(tenantId));
    }

    [Fact]
    public async Task CommitMeters_AfterLocations_SavesInstalledMeterAndSpare()
    {
        var (tenantId, token) = await SignInAsync();
        await SaveLocationAsync(token, "LOC-076");
        await SaveLocationAsync(token, "LOC-080");
        var csv = MeterFile(
            "EX-10076,Zenner,ZSUR,2 in,ultrasonic,6,gallons,10,installed,,LOC-076,1/1/2027,0",
            "EX-10080,Zenner,ZSUR,1 in,ultrasonic,7,gallons,1,installed,,LOC-080,2027-01-01,0",
            "EX-19001,Zenner,ZSUR,5/8 x 3/4 in,ultrasonic,7,gallons,1,in stock,,,,");

        var response = await UploadAsync(token, "/imports/meters", csv);
        var result = await ReadResultAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(3, result.SavedRows);
        Assert.Equal(0, await CountAsync<Account>(tenantId));

        await using var scope = _factory.Services.CreateAsyncScope();
        var current = scope.ServiceProvider.GetRequiredService<CurrentTenant>();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        current.Id = tenantId;
        var large = await db.Meters.SingleAsync(meter => meter.SerialNo == "EX-10076");
        Assert.Equal("EX-10076", large.SerialNoNormalized);
        Assert.Equal("Zenner", large.Make);
        Assert.Equal("ZSUR", large.Model);
        Assert.Equal("2 in", large.Size);
        Assert.Equal("ultrasonic", large.Type);
        Assert.Equal(6, large.RegisterDigits);
        Assert.Equal("gallons", large.Unit);
        Assert.Equal(10m, large.Multiplier);
        Assert.Equal("installed", large.Status);
        Assert.Null(large.PurchaseDate);
        var largeLocation = await db.ServiceLocations.SingleAsync(location => location.LocationCode == "LOC-076");
        var largeInstall = await db.MeterInstallations.SingleAsync(installation => installation.MeterId == large.Id);
        Assert.Equal(largeLocation.Id, largeInstall.ServiceLocationId);
        Assert.Equal(new DateTimeOffset(2027, 1, 1, 8, 0, 0, TimeSpan.Zero), largeInstall.StartAt);
        Assert.Equal(0m, largeInstall.InstallReading);
        Assert.Null(largeInstall.EndAt);

        var oneInch = await db.Meters.SingleAsync(meter => meter.SerialNo == "EX-10080");
        Assert.Equal("1 in", oneInch.Size);
        Assert.Equal(7, oneInch.RegisterDigits);
        Assert.Equal(1m, oneInch.Multiplier);

        var spare = await db.Meters.SingleAsync(meter => meter.SerialNo == "EX-19001");
        Assert.Equal("in stock", spare.Status);
        Assert.Equal(0, await db.MeterInstallations.CountAsync(installation => installation.MeterId == spare.Id));
        Assert.Equal(2, await db.MeterInstallations.CountAsync());

        var status = await StatusAsync(token);
        Assert.Equal(3, status.MeterCount);
        Assert.Equal(2, status.ServiceLocationCount);
    }

    [Fact]
    public async Task CommitMeters_WithOneBadRow_SavesNothing()
    {
        var (tenantId, token) = await SignInAsync();
        await SaveLocationAsync(token, "LOC-001");
        var csv = MeterFile(
            "EX-10001,Zenner,ZSUR,5/8 x 3/4 in,ultrasonic,7,gallons,1,installed,,LOC-001,1/1/2027,0",
            "EX-10001,Zenner,ZSUR,5/8 x 3/4 in,ultrasonic,7,gallons,1,installed,,LOC-404,not-a-date,",
            "EX-19001,Zenner,ZSUR,5/8 x 3/4 in,ultrasonic,7,gallons,1,in stock,,LOC-001,,");

        var response = await UploadAsync(token, "/imports/meters", csv);
        var result = await ReadResultAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(2, result.GoodRows);
        Assert.Equal(1, result.ErrorRows);
        Assert.Equal(0, result.SavedRows);
        Assert.Contains(result.Errors, error =>
            error.Row == 3
            && error.Message.Contains("Serial number EX-10001 for Zenner is already used on row 2.", StringComparison.Ordinal)
            && error.Message.Contains("Location number LOC-404 was not found.", StringComparison.Ordinal)
            && error.Message.Contains("InstallDate 'not-a-date' is not a valid date.", StringComparison.Ordinal)
            && error.Message.Contains("InstallReading is required for an installed meter.", StringComparison.Ordinal));
        Assert.Equal(0, await CountAsync<Meter>(tenantId));
        Assert.Equal(0, await CountAsync<MeterInstallation>(tenantId));
    }

    [Fact]
    public async Task CommitMeters_StatusOtherThanInstalled_LeavesTheInstallationBlank()
    {
        var (tenantId, token) = await SignInAsync();
        await SaveLocationAsync(token, "LOC-001");
        var csv = MeterFile(
            "EX-19001,Zenner,ZSUR,5/8 x 3/4 in,ultrasonic,7,gallons,1,in stock,,LOC-001,1/1/2027,12",
            "EX-19002,Zenner,ZSUR,5/8 x 3/4 in,ultrasonic,7,gallons,1,received,,,,");

        var response = await UploadAsync(token, "/imports/meters", csv);
        var result = await ReadResultAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, result.SavedRows);
        Assert.Equal(2, await CountAsync<Meter>(tenantId));
        Assert.Equal(0, await CountAsync<MeterInstallation>(tenantId));
    }

    [Fact]
    public async Task CommitMeters_StoresInstallDateAsPacificMidnightUtc()
    {
        var (tenantId, token) = await SignInAsync();
        await SaveLocationAsync(token, "LOC-001");
        await SaveLocationAsync(token, "LOC-002");
        var csv = MeterFile(
            "EX-10001,Zenner,ZSUR,5/8 x 3/4 in,ultrasonic,7,gallons,1,installed,,LOC-001,2027-01-01,0",
            "EX-10002,Zenner,ZSUR,5/8 x 3/4 in,ultrasonic,7,gallons,1,installed,,LOC-002,2027-07-01,0");

        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(token, "/imports/meters", csv)).StatusCode);

        await using var scope = _factory.Services.CreateAsyncScope();
        var current = scope.ServiceProvider.GetRequiredService<CurrentTenant>();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        current.Id = tenantId;
        var winter = await db.MeterInstallations.SingleAsync(installation => installation.Meter.SerialNo == "EX-10001");
        var summer = await db.MeterInstallations.SingleAsync(installation => installation.Meter.SerialNo == "EX-10002");
        Assert.Equal(new DateTimeOffset(2027, 1, 1, 8, 0, 0, TimeSpan.Zero), winter.StartAt);
        Assert.Equal(new DateTimeOffset(2027, 7, 1, 7, 0, 0, TimeSpan.Zero), summer.StartAt);
    }

    [Fact]
    public async Task CommitMeters_WhenLocationAlreadyHasAMeter_SavesNothing()
    {
        var (tenantId, token) = await SignInAsync();
        await SaveLocationAsync(token, "LOC-001");
        var first = MeterFile("EX-10001,Zenner,ZSUR,5/8 x 3/4 in,ultrasonic,7,gallons,1,installed,,LOC-001,1/1/2027,0");
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(token, "/imports/meters", first)).StatusCode);

        var second = MeterFile(
            "ex-10001,zenner,ZSUR,5/8 x 3/4 in,ultrasonic,7,gallons,1,installed,,LOC-001,2027-02-01,1",
            "EX-19002,Zenner,ZSUR,5/8 x 3/4 in,ultrasonic,7,gallons,1,in stock,,,,");
        var response = await UploadAsync(token, "/imports/meters", second);
        var result = await ReadResultAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, result.SavedRows);
        Assert.Contains(result.Errors, error =>
            error.Row == 2 && error.Message.Contains("Serial number ex-10001 for zenner already exists with different details.", StringComparison.Ordinal));
        Assert.Equal(1, await CountAsync<Meter>(tenantId));
        Assert.Equal(1, await CountAsync<MeterInstallation>(tenantId));
    }

    [Fact]
    public async Task PreviewReadings_DoesNotSave()
    {
        var (tenantId, token) = await SignInAsync();
        await SaveMeterAsync(token, "LOC-001", "2020-01-01");

        var response = await UploadAsync(token, "/imports/readings/preview", ReadingFile(
            "LOC-001,2026-05-15,10777,cubic feet,regular,import,valid,,"));
        var result = await ReadResultAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, result.GoodRows);
        Assert.Equal(0, result.ErrorRows);
        Assert.Equal(0, result.SavedRows);
        Assert.Equal(0, await CountAsync<Reading>(tenantId));
    }

    [Fact]
    public async Task CommitReadings_BeforeAMeter_ListsTheRowAndSavesNothing()
    {
        var (tenantId, token) = await SignInAsync();
        await SaveLocationAsync(token, "LOC-001");
        var csv = ReadingFile(
            "LOC-001,2026-05-15,10777,cubic feet,regular,import,valid,,",
            "LOC-404,2026-05-15,10,cubic feet,regular,import,valid,,");

        var response = await UploadAsync(token, "/imports/readings", csv);
        var result = await ReadResultAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, result.GoodRows);
        Assert.Equal(2, result.ErrorRows);
        Assert.Equal(0, result.SavedRows);
        Assert.Contains("Location number LOC-001 has no meter.", result.Errors[0].Message, StringComparison.Ordinal);
        Assert.Contains("Location number LOC-404 was not found.", result.Errors[1].Message, StringComparison.Ordinal);
        Assert.Equal(0, await CountAsync<Reading>(tenantId));
    }

    [Fact]
    public async Task CommitReadings_WithOneBadRow_SavesNothing()
    {
        var (tenantId, token) = await SignInAsync();
        await SaveMeterAsync(token, "LOC-001", "2020-01-01");
        var csv = ReadingFile(
            "LOC-001,2026-05-15,10777,cubic feet,regular,import,valid,,",
            "LOC-001,not-a-date,nope,buckets,regular,import,valid,,",
            "LOC-001,5/15/2026,1,cubic feet,regular,import,valid,,");

        var response = await UploadAsync(token, "/imports/readings", csv);
        var result = await ReadResultAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(1, result.GoodRows);
        Assert.Equal(2, result.ErrorRows);
        Assert.Equal(0, result.SavedRows);
        Assert.Contains(result.Errors, error =>
            error.Row == 3
            && error.Message.Contains("ReadDate 'not-a-date' is not a valid date.", StringComparison.Ordinal)
            && error.Message.Contains("RegisterValue 'nope' is not a number zero or greater.", StringComparison.Ordinal)
            && error.Message.Contains("Unit must be gallons, cubic feet, or hundred cubic feet.", StringComparison.Ordinal));
        Assert.Contains(result.Errors, error =>
            error.Row == 4
            && error.Message.Contains("Location number LOC-001 on 2026-05-15 is already used on row 2.", StringComparison.Ordinal));
        Assert.Equal(0, await CountAsync<Reading>(tenantId));
    }

    [Fact]
    public async Task CommitReadings_AfterAMeter_SavesTheRouteSheet()
    {
        var (tenantId, token) = await SignInAsync();
        await SaveMeterAsync(token, "LOC-001", "2020-01-01", multiplier: "10");
        var csv = ReadingFile(
            "LOC-001,2026-01-15,1000,cubic feet,regular,import,valid,,",
            "LOC-001,2026-07-15,6230,gallons,initial,import,suspect,check,\"Lower than previous reading 10,777; not a rollover\"");

        var response = await UploadAsync(token, "/imports/readings", csv);
        var result = await ReadResultAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, result.SavedRows);
        Assert.Empty(result.Errors);

        await using var scope = _factory.Services.CreateAsyncScope();
        var current = scope.ServiceProvider.GetRequiredService<CurrentTenant>();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        current.Id = tenantId;
        var readings = (await db.Readings.ToListAsync()).OrderBy(reading => reading.ReadAt).ToList();
        Assert.Equal(2, readings.Count);
        Assert.All(readings, reading => Assert.False(string.IsNullOrWhiteSpace(reading.ImportBatchId)));
        Assert.Equal(readings[0].ImportBatchId, readings[1].ImportBatchId);

        var winter = readings[0];
        Assert.Equal(new DateTimeOffset(2026, 1, 15, 8, 0, 0, TimeSpan.Zero), winter.ReadAt);
        Assert.Equal(1000m, winter.RegisterValue);
        Assert.Equal("cubic feet", winter.Unit);
        Assert.Equal(10m, winter.Multiplier);
        Assert.Equal("regular", winter.ReadType);
        Assert.Equal("import", winter.Source);
        Assert.Equal("valid", winter.Status);
        Assert.Null(winter.ReaderNote);
        Assert.False(winter.Estimated);
        Assert.Equal(tenantId, winter.TenantId);

        var summer = readings[1];
        Assert.Equal(new DateTimeOffset(2026, 7, 15, 7, 0, 0, TimeSpan.Zero), summer.ReadAt);
        Assert.Equal(6230m, summer.RegisterValue);
        Assert.Equal("gallons", summer.Unit);
        Assert.Equal("initial", summer.ReadType);
        Assert.Equal("suspect", summer.Status);
        Assert.Equal("Lower than previous reading 10,777; not a rollover", summer.ReaderNote);
        Assert.Equal(winter.MeterId, summer.MeterId);

        var status = await StatusAsync(token);
        Assert.Equal(2, status.ReadingCount);
    }

    [Fact]
    public async Task CommitReadings_BeforeTheInstallDate_UsesTheEarliestMeter()
    {
        var (tenantId, token) = await SignInAsync();
        await SaveMeterAsync(token, "LOC-001", "2026-03-01");

        var response = await UploadAsync(token, "/imports/readings", ReadingFile(
            "LOC-001,12/15/2025,500,cubic feet,regular,import,valid,,"));
        var result = await ReadResultAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, result.SavedRows);

        await using var scope = _factory.Services.CreateAsyncScope();
        var current = scope.ServiceProvider.GetRequiredService<CurrentTenant>();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        current.Id = tenantId;
        var reading = await db.Readings.SingleAsync();
        var meter = await db.Meters.SingleAsync();
        Assert.Equal(meter.Id, reading.MeterId);
        Assert.Equal(new DateTimeOffset(2025, 12, 15, 8, 0, 0, TimeSpan.Zero), reading.ReadAt);
    }

    [Fact]
    public async Task CommitReadings_AfterTheMeterWasRemoved_SavesNothing()
    {
        var (tenantId, token) = await SignInAsync();
        await SaveMeterAsync(token, "LOC-001", "2020-01-01");
        await using (var scope = _factory.Services.CreateAsyncScope())
        {
            var current = scope.ServiceProvider.GetRequiredService<CurrentTenant>();
            var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
            current.Id = tenantId;
            var installation = await db.MeterInstallations.SingleAsync();
            installation.EndAt = new DateTimeOffset(2026, 6, 1, 7, 0, 0, TimeSpan.Zero);
            await db.SaveChangesAsync();
        }

        var response = await UploadAsync(token, "/imports/readings", ReadingFile(
            "LOC-001,2026-07-15,10,cubic feet,regular,import,valid,,"));
        var result = await ReadResultAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, result.SavedRows);
        Assert.Contains("had no meter installed on 2026-07-15", result.Errors[0].Message, StringComparison.Ordinal);
        Assert.Equal(0, await CountAsync<Reading>(tenantId));
    }

    [Fact]
    public async Task CommitReadings_WhenTheDayAlreadyExists_SavesNothing()
    {
        var (tenantId, token) = await SignInAsync();
        await SaveMeterAsync(token, "LOC-001", "2020-01-01");
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(token, "/imports/readings", ReadingFile(
            "LOC-001,2026-05-15,1000,cubic feet,regular,import,valid,,"))).StatusCode);

        var response = await UploadAsync(token, "/imports/readings", ReadingFile(
            "LOC-001,5/15/2026,2000,cubic feet,regular,import,valid,,",
            "LOC-001,2026-06-15,3000,cubic feet,regular,import,valid,,"));
        var result = await ReadResultAsync(response);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, result.SavedRows);
        Assert.Contains("already has a different reading on 2026-05-15", result.Errors[0].Message, StringComparison.Ordinal);
        Assert.Equal(1, result.ConflictRows);
        Assert.Equal(1, await CountAsync<Reading>(tenantId));
        Assert.Equal(1000m, await RegisterAsync(tenantId));
    }

    [Fact]
    public async Task CommitReadings_WhenSameReadingExists_SkipsMatchedAndSavesNew()
    {
        var (tenantId, token) = await SignInAsync();
        await SaveMeterAsync(token, "LOC-001", "2020-01-01");
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(token, "/imports/readings", ReadingFile(
            "LOC-001,2026-05-15,1000,cubic feet,regular,import,valid,,"))).StatusCode);

        var csv = ReadingFile(
            "LOC-001,5/15/2026,1000,cubic feet,regular,import,valid,,",
            "LOC-001,2026-06-15,3000,cubic feet,regular,import,valid,,");
        var preview = await UploadAsync(token, "/imports/readings/preview", csv);
        var previewResult = await ReadResultAsync(preview);
        Assert.Equal(HttpStatusCode.OK, preview.StatusCode);
        Assert.Equal(1, previewResult.NewRows);
        Assert.Equal(1, previewResult.MatchedRows);
        Assert.Equal(0, previewResult.ConflictRows);

        var response = await UploadAsync(token, "/imports/readings", csv);
        var result = await ReadResultAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(1, result.SavedRows);
        Assert.Equal(2, await CountAsync<Reading>(tenantId));
    }

    private async Task SaveMeterAsync(string token, string code, string installDate, string multiplier = "1")
    {
        await SaveLocationAsync(token, code);
        var csv = MeterFile(
            $"EX-{code},Zenner,ZSUR,5/8 x 3/4 in,ultrasonic,6,cubic feet,{multiplier},installed,,{code},{installDate},0");
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(token, "/imports/meters", csv)).StatusCode);
    }

    private static string ReadingFile(params string[] rows) =>
        ReadingHeader + "\n" + string.Join("\n", rows) + "\n";

    private async Task<decimal> RegisterAsync(Guid tenantId)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var current = scope.ServiceProvider.GetRequiredService<CurrentTenant>();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        current.Id = tenantId;
        return (await db.Readings.SingleAsync()).RegisterValue;
    }

    private async Task SaveLocationAsync(string token, string code)
    {
        var csv = LocationHeader + $"\n1,{code},1 Main,apn,Gilroy,California,95020,house,Active\n";
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(token, "/imports/service-locations", csv)).StatusCode);
    }

    private static string MeterFile(params string[] rows) =>
        MeterHeader + "\n" + string.Join("\n", rows) + "\n";

    private async Task SaveParentsAsync(string token)
    {
        var accounts = AccountRow("NA-0001", "Ada");
        var locations = LocationHeader + "\n1,LOC-001,1 Main,apn,Gilroy,California,95020,house,Active\n2,LOC-002,2 Main,apn,Gilroy,California,95020,land,Active\n";
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(token, "/imports/service-locations", locations)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await UploadAsync(token, "/imports/accounts", accounts)).StatusCode);
    }

    private static string AccountRow(string number, string name) =>
        AccountHeader + $"\n{number},{name},,,,,,,,,Active,,\n";

    private async Task<(Guid TenantId, string Token)> SignInAsync(MemberRole role = MemberRole.BillingClerk)
    {
        var tenantId = Guid.NewGuid();
        var email = $"import-{Guid.NewGuid():N}@example.com";
        await CreateUserAsync(email, role, tenantId, $"Import {tenantId:N}");

        var slug = TestHosts.SlugFor(tenantId);
        var login = await TestLogin.TenantAsync(_client, email, Password, slug);
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var body = await login.Content.ReadFromJsonAsync<LoginResponse>();
        Assert.NotNull(body);
        _hosts.Remember(body.Token, slug);
        return (tenantId, body.Token);
    }

    private async Task<HttpResponseMessage> UploadAsync(string token, string path, string csv)
    {
        var request = TestLogin.Authorized(token, HttpMethod.Post, path, _hosts);
        var content = new MultipartFormDataContent();
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(csv));
        file.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        content.Add(file, "file", "import.csv");
        request.Content = content;
        return await _client.SendAsync(request);
    }

    private async Task<ImportStatusResponse> StatusAsync(string token)
    {
        var request = TestLogin.Authorized(token, HttpMethod.Get, "/imports/status", _hosts);
        var response = await _client.SendAsync(request);
        response.EnsureSuccessStatusCode();
        var status = await response.Content.ReadFromJsonAsync<ImportStatusResponse>();
        Assert.NotNull(status);
        return status;
    }

    private static async Task<ImportResult> ReadResultAsync(HttpResponseMessage response)
    {
        var result = await response.Content.ReadFromJsonAsync<ImportResult>();
        Assert.NotNull(result);
        return result;
    }

    private static async Task<string?> ReadErrorAsync(HttpResponseMessage response)
    {
        using var document = await System.Text.Json.JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        return document.RootElement.GetProperty("error").GetString();
    }

    private async Task<int> CountAsync<TEntity>(Guid tenantId)
        where TEntity : class, ITenantOwned
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var current = scope.ServiceProvider.GetRequiredService<CurrentTenant>();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        current.Id = tenantId;
        return await db.Set<TEntity>().CountAsync();
    }

    private async Task<Account> FindAccountAsync(Guid tenantId, string number)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var current = scope.ServiceProvider.GetRequiredService<CurrentTenant>();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        current.Id = tenantId;
        return await db.Accounts.SingleAsync(account => account.AccountNumber == number);
    }

    private async Task CreateUserAsync(string email, MemberRole role, Guid tenantId, string tenantName)
    {
        await using var scope = _factory.Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var db = scope.ServiceProvider.GetRequiredService<WaterFlowDbContext>();
        db.Tenants.Add(TestHosts.NewTenant(tenantId, tenantName));
        await db.SaveChangesAsync();

        var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true };
        var created = await users.CreateAsync(user, Password);
        Assert.True(created.Succeeded, string.Join(" ", created.Errors.Select(error => error.Description)));
        db.Memberships.Add(new Membership
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TenantId = tenantId,
            Role = role
        });
        await db.SaveChangesAsync();
    }
}
