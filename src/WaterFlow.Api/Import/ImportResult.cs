namespace WaterFlow.Api.Import;

public sealed record ImportRowError(int Row, string Message);

public sealed record ImportResult(int GoodRows, int ErrorRows, int SavedRows, IReadOnlyList<ImportRowError> Errors);
