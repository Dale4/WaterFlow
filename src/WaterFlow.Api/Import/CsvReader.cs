using System.Text;

namespace WaterFlow.Api.Import;

public sealed record CsvTable(IReadOnlyList<string> Headers, IReadOnlyList<CsvRow> Rows);

public sealed record CsvRow(int LineNumber, IReadOnlyList<string> Cells);

public static class CsvReader
{
    public static CsvTable Parse(string text)
    {
        if (text.Length > 0 && text[0] == '\uFEFF')
            text = text[1..];

        var records = new List<(int Line, List<string> Cells)>();
        var cells = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;
        var line = 1;
        var recordLine = 1;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\r')
                continue;

            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    if (c == '\n')
                        line++;
                    field.Append(c);
                }

                continue;
            }

            if (c == '"')
            {
                inQuotes = true;
                continue;
            }

            if (c == ',')
            {
                cells.Add(field.ToString());
                field.Clear();
                continue;
            }

            if (c == '\n')
            {
                FinishRecord(records, ref cells, field, recordLine);
                line++;
                recordLine = line;
                continue;
            }

            field.Append(c);
        }

        if (inQuotes)
            throw new FormatException("A quoted value is missing its closing quote.");

        if (field.Length > 0 || cells.Count > 0)
            FinishRecord(records, ref cells, field, recordLine);

        if (records.Count == 0)
            return new CsvTable([], []);

        var headers = records[0].Cells.Select(cell => cell.Trim().TrimStart('\uFEFF')).ToList();
        var rows = records.Skip(1).Select(record => new CsvRow(record.Line, record.Cells)).ToList();
        return new CsvTable(headers, rows);
    }

    private static void FinishRecord(
        List<(int Line, List<string> Cells)> records,
        ref List<string> cells,
        StringBuilder field,
        int recordLine)
    {
        cells.Add(field.ToString());
        field.Clear();
        if (cells.Any(cell => cell.Trim().Length > 0))
            records.Add((recordLine, cells));
        cells = [];
    }
}
