# Desktop scheduled task: runner check

Throwaway, for the ticket [Prove the unattended runner on the laptop](../../.scratch/ai-task-system/issues/15-unattended-runners.md). Paste everything below the line as the task's prompt.

---

This is an unattended test run. Do every step even if an earlier one fails, and never ask a question: there is no one to answer. Keep email content out of your output and out of the stub; report counts and yes or no only.

1. Call the `stub_write` tool from the `connector-stub` MCP server with the text `desktop run started` followed by the local date and time.
2. Using the Gmail connector, search for threads from the last 2 days. Note how many came back, or the exact error.
3. Using the `gh` CLI, list open pull requests in `sillsdev/harmony` and open issues in `sillsdev/languageforge-lexbox`. Note how many of each came back, or the exact error.
4. Call `stub_write` with one line in this form: `desktop run result: gmail=<count or error>; harmony_prs=<count or error>; lexbox_issues=<count or error>`.
5. Call `stub_read` and report the last four notes.

Finish with a three-line summary: which of Gmail, GitHub and the stub worked, and whether any step asked for permission.
