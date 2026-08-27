using System.IO;
using System.Text;

namespace PDFExport.Services;

public sealed class SharedParameterGroup
{
    public required int Id { get; init; }
    public required string Name { get; init; }
    public List<string> Parameters { get; } = [];

    public override string ToString() => Name;
}

public static class SharedParameterFileParser
{
    public static IReadOnlyList<SharedParameterGroup> Parse(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            throw new FileNotFoundException("Shared parameter file not found.", path);
        }

        string[] lines = ReadLines(path);
        var groups = new Dictionary<int, SharedParameterGroup>();

        foreach (string raw in lines)
        {
            string line = raw.TrimEnd('\r');
            if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#') || line.StartsWith('*'))
            {
                continue;
            }

            string[] fields = line.Split('\t');
            if (fields.Length < 3)
            {
                continue;
            }

            if (fields[0].Equals("GROUP", StringComparison.OrdinalIgnoreCase)
                && int.TryParse(fields[1], out int groupId))
            {
                groups[groupId] = new SharedParameterGroup
                {
                    Id = groupId,
                    Name = fields[2].Trim()
                };
                continue;
            }

            if (!fields[0].Equals("PARAM", StringComparison.OrdinalIgnoreCase) || fields.Length < 6)
            {
                continue;
            }

            string parameterName = fields[2].Trim();
            if (string.IsNullOrWhiteSpace(parameterName) || !int.TryParse(fields[5], out int paramGroupId))
            {
                continue;
            }

            if (!groups.TryGetValue(paramGroupId, out SharedParameterGroup? group))
            {
                group = new SharedParameterGroup
                {
                    Id = paramGroupId,
                    Name = $"Group {paramGroupId}"
                };
                groups[paramGroupId] = group;
            }

            if (!group.Parameters.Contains(parameterName, StringComparer.OrdinalIgnoreCase))
            {
                group.Parameters.Add(parameterName);
            }
        }

        return groups.Values
            .OrderBy(group => group.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    private static string[] ReadLines(string path)
    {
        Encoding[] encodings =
        [
            Encoding.Unicode,
            Encoding.UTF8,
            Encoding.Default
        ];

        foreach (Encoding encoding in encodings)
        {
            try
            {
                string[] lines = File.ReadAllLines(path, encoding);
                if (lines.Any(line => line.StartsWith("*GROUP", StringComparison.OrdinalIgnoreCase)
                                      || line.StartsWith("GROUP\t", StringComparison.OrdinalIgnoreCase)
                                      || line.StartsWith("*PARAM", StringComparison.OrdinalIgnoreCase)
                                      || line.StartsWith("PARAM\t", StringComparison.OrdinalIgnoreCase)))
                {
                    return lines;
                }
            }
            catch
            {
                // Try the next encoding.
            }
        }

        return File.ReadAllLines(path);
    }
}
