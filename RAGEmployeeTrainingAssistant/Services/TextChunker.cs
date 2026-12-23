using System.Text.RegularExpressions;

namespace RAGEmployeeTrainingAssistant.Services;

public class TextChunker
{
    public record Passage(string Section, string Content);

    public List<string> SplitText(string text, int chunkSize = 1000, int overlap = 150)
    {
        if (chunkSize <= 0 || overlap < 0 || overlap >= chunkSize)
            throw new ArgumentException("Invalid chunk size or overlap.");
        var result = new List<string>();
        for (int start = 0; start < text.Length;)
        {
            int length = Math.Min(chunkSize, text.Length - start);
            var part = text.Substring(start, length).Trim();
            if (part.Length > 0) result.Add(part);
            if (start + length >= text.Length) break;
            start += chunkSize - overlap;
        }
        return result;
    }

    // Heading detection is a simple heuristic. Word counts approximate token limits.
    public List<Passage> SplitSections(string text, int maxWords = 140, int overlap = 25)
    {
        if (maxWords < 10 || overlap < 0 || overlap >= maxWords)
            throw new ArgumentException("Invalid passage size or overlap.");
        var sections = new List<(string Heading, List<string> Lines)>();
        sections.Add(("Document", new List<string>()));
        foreach (var raw in text.Replace("\r", "").Split('\n'))
        {
            var line = raw.Trim();
            if (line.Length > 0 && line.Length <= 90 &&
                (line.StartsWith("#") ||
                 Regex.IsMatch(line, @"^\d+(\.\d+)*[.)]?\s+[A-Za-z]") ||
                 (line.Any(char.IsLetter) && line == line.ToUpperInvariant() && line.Length > 3)))
            {
                sections.Add((line.TrimStart('#', ' '), new List<string>()));
            }
            else if (line.Length > 0) sections[^1].Lines.Add(line);
        }
        var result = new List<Passage>();
        foreach (var (heading, lines) in sections)
        {
            var words = Regex.Split(string.Join(" ", lines).Trim(), @"\s+")
                .Where(w => w.Length > 0).ToArray();
            for (int start = 0; start < words.Length;)
            {
                int length = Math.Min(maxWords, words.Length - start);
                result.Add(new Passage(heading, string.Join(" ", words, start, length)));
                if (start + length >= words.Length) break;
                start += maxWords - overlap;
            }
        }
        return result;
    }
}
