namespace AiTasks.Host;

/// <summary>
/// Where the person keeps tasks outside this system, and how Claude imports them. Configured per machine
/// (settings.json or environment), because the ids are the person's own and the repository is public.
/// </summary>
public class ImportSources(IConfiguration config)
{
    public const string GoogleTasksSheetKey = "AITASKS_GOOGLE_TASKS_SHEET";

    public object Describe()
    {
        var sheet = config[GoogleTasksSheetKey];
        if (string.IsNullOrWhiteSpace(sheet))
            return new { sources = Array.Empty<object>(), note = $"Nothing configured. Set {GoogleTasksSheetKey} in settings.json to the spreadsheet id." };
        return new
        {
            sources = new[]
            {
                new
                {
                    name = "Google Tasks",
                    how = "The person's own Apps Script mirrors their Google Tasks into a spreadsheet. Read it with the Google Sheets connector.",
                    spreadsheetId = sheet.Trim(),
                    range = "Tasks!A:J",
                    columns = "List, Title, Notes, Due (yyyy-MM-dd), Status (open or done), Link, Sync, Task ID, List ID, Updated",
                    instructions = GoogleTasksInstructions,
                },
            },
        };
    }

    private const string GoogleTasksInstructions = """
        A row's external id is "gtask:" followed by its Task ID. Call find_links with the ids of every row to learn which are already here.

        - An open row that is not here: import it as a task, the way you would triage a capture. Keep the person's meaning; tidy the title only if it is a raw email subject. Put Notes in the task's notes and Due as its due date. Choose the area and project it belongs to; the List column is a hint, and "My Tasks" means no particular list.
          Give it exactly one link, with the row's external id: kind "email" if Link is a mail.google.com address (label: the title as written), "keep-note" for keep.google.com, otherwise "google-task".
        - A done row whose task here is still open: the person finished it in Google Tasks, so complete the task. No need to ask.
        - A done row that is not here: skip it.
        - Never write to the sheet. Its Sync column belongs to the script, and Google Tasks stays as the person left it.

        Finish by saying what you imported and what you completed, in a line each.
        """;
}
