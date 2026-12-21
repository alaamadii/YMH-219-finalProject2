using System.Text.Json;
using System.Text.RegularExpressions;

namespace ProjectBrain.Application.Prompts;

public static partial class ConversationMemory
{
    public static string Import(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        text = text.Trim();
        if (!text.StartsWith('{') && !text.StartsWith('[')) return text;
        try
        {
            using var doc = JsonDocument.Parse(text);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Array && root.GetArrayLength() == 1) root = root[0];
            var nodes = root.GetProperty("mapping");
            var id = root.GetProperty("current_node").GetString();
            var visited = new HashSet<string>(StringComparer.Ordinal);
            var messages = new Stack<string>();
            while (id != null)
            {
                if (!visited.Add(id)) throw new InvalidDataException("Conversation contains a parent cycle.");
                var node = nodes.GetProperty(id);
                id = node.GetProperty("parent").GetString();
                if (!node.TryGetProperty("message", out var message) || message.ValueKind != JsonValueKind.Object) continue;
                var role = message.GetProperty("author").GetProperty("role").GetString();
                if (role is not ("user" or "assistant")) continue;
                if (!message.GetProperty("content").TryGetProperty("parts", out var parts)) continue;
                var body = string.Join(Environment.NewLine, parts.EnumerateArray()
                    .Where(p => p.ValueKind == JsonValueKind.String).Select(p => p.GetString()));
                if (!string.IsNullOrWhiteSpace(body)) messages.Push($"{role}: {body}");
            }
            if (messages.Count == 0) throw new InvalidDataException("No readable conversation messages.");
            return string.Join(Environment.NewLine, messages);
        }
        catch (Exception ex) when (ex is JsonException or KeyNotFoundException or InvalidOperationException)
        {
            throw new InvalidDataException("Choose plain text or a single ChatGPT conversation JSON object.", ex);
        }
    }

    [GeneratedRegex(@"\b(?:(?<blocked>blocked|blocker|failed|broken|مشكلة|عائق|فشل|متعطل)|(?<next>next|todo|remaining|pending|not (?:done|completed|fixed|implemented|finished)|ما خلصنا|مش جاهز|وبكرا|بكرا|بدنا|باقي|المتبقي|القادم|لاحقا|لم يتم)|(?<decision>decision|decided|agreed|قررنا|وقررنا|اتفقنا|اعتمدنا|القرار)|(?<done>done|completed|implemented|fixed|finished|خلصنا|أنجزنا|انجزنا|نفذنا|تم (?:تنفيذ|إصلاح|اصلاح|إنجاز|انجاز|تفعيل|إضافة|اضافة|حل|اختبار)))\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex Signal();

    public static string Summarize(string transcript) => string.Join(Environment.NewLine,
        Extract(transcript).GroupBy(f => f.Label).SelectMany(group => group.TakeLast(2))
            .Select(f => $"{f.Label}: {(f.Text.Length > 180 ? f.Text[..180] + "…" : f.Text)}"));

    public static IEnumerable<string> NextActions(string transcript) =>
        Extract(transcript).Where(f => f.Label == "Next" && f.Text.Length is >= 5 and <= 160)
            .Select(f => f.Text).Reverse().Take(2);

    private static List<(string Label, string Text)> Extract(string transcript)
    {
        var clean = SecretRiskRedactor.Redact(transcript, "Conversation").Value;
        var facts = new List<(string Label, string Text)>();
        var states = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var clause in clean.Replace(". ", "\n", StringComparison.Ordinal).Split(['\n', '،', ';', '؛'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var match = Signal().Match(clause);
            if (!match.Success || clause.EndsWith('?') || clause.EndsWith('؟')) continue;
            var label = match.Groups["blocked"].Success ? "Blocker" :
                match.Groups["next"].Success ? "Next" :
                match.Groups["decision"].Success ? "Decision" : "Reported done";
            var subject = clause[(match.Index + match.Length)..].Trim(' ', ':', '.', '-', '!');
            if (subject.Length > 0 && label != "Decision")
            {
                if (states.TryGetValue(subject, out var prior) && (prior == "Reported done") != (label == "Reported done"))
                    facts.Add(("Possible conflict", subject));
                states[subject] = label;
            }
            facts.Add((label, clause));
        }
        return facts;
    }
}
