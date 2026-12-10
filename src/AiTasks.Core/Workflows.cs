using System.Reflection;
using System.Text.RegularExpressions;

namespace AiTasks.Core;

/// <summary>A stage of a workflow: its name and the markdown under its heading.</summary>
public record WorkflowStage(string Name, string Text)
{
    /// <summary>A stage whose text says "Final.": the project is over, so it leaves the pipeline.</summary>
    public bool Final { get; } = Regex.IsMatch(Text, @"\bFinal\b[.,]");
}

/// <summary>
/// A way of running a project, written as markdown for Claude to follow: a title, how to run it,
/// then one "## Stage" heading per stage in order. Only the stage names mean anything to the code.
/// </summary>
public record Workflow(string Name, string Text, IReadOnlyList<WorkflowStage> Stages)
{
    public WorkflowStage? Stage(string name) =>
        Stages.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));

    public static Workflow Parse(string name, string markdown)
    {
        // Windows checkouts and editors bring CRLF, which would leave a \r on every stage name.
        markdown = markdown.Replace("\r\n", "\n");
        var stages = new List<WorkflowStage>();
        var headings = Regex.Matches(markdown, @"^##[ \t]+(.+?)[ \t]*$", RegexOptions.Multiline);
        for (var i = 0; i < headings.Count; i++)
        {
            var start = headings[i].Index + headings[i].Length;
            var end = i + 1 < headings.Count ? headings[i + 1].Index : markdown.Length;
            stages.Add(new WorkflowStage(headings[i].Groups[1].Value, markdown[start..end].Trim()));
        }
        return new Workflow(name, markdown, stages);
    }
}

/// <summary>
/// The workflows this replica knows. Built in ones ship with the app (Workflows/*.md in this assembly);
/// a file of the same name in the override folder replaces one, and a new name adds one.
/// </summary>
public class Workflows
{
    private readonly Dictionary<string, Workflow> _all = new(StringComparer.OrdinalIgnoreCase);

    public Workflows(string? overrideFolder = null)
    {
        var assembly = typeof(Workflows).Assembly;
        foreach (var resource in assembly.GetManifestResourceNames().Where(r => r.EndsWith(".md")))
        {
            using var reader = new StreamReader(assembly.GetManifestResourceStream(resource)!);
            var name = resource.Split('.')[^2];
            _all[name] = Workflow.Parse(name, reader.ReadToEnd());
        }
        if (overrideFolder is not null && Directory.Exists(overrideFolder))
            foreach (var file in Directory.EnumerateFiles(overrideFolder, "*.md"))
            {
                var name = Path.GetFileNameWithoutExtension(file);
                _all[name] = Workflow.Parse(name, File.ReadAllText(file));
            }
    }

    public IReadOnlyCollection<Workflow> All => _all.Values;

    public Workflow? Find(string name) => _all.GetValueOrDefault(name);
}
