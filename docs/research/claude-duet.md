# Claude Duet: what it is and whether it can make the task system proactive

Researched 2026-11-20 for ticket [01-claude-duet](../../.scratch/ai-task-system/issues/01-claude-duet.md).

Claude Duet is in research preview, so everything here can change. Claims are cited to Anthropic pages. Anything marked **Unconfirmed** has no primary source.

## Sources

| Key | Page | Owner |
| --- | --- | --- |
| [A] | [Introducing Claude Duet](https://www.claude.com/resources/articles/claude-duet) | Anthropic announcement |
| [P] | [Claude Duet product page](https://claude.com/product/claude-duet) | Anthropic |
| [H] | [Get started with Claude Duet](https://support.claude.com/en/articles/17631495-get-started-with-claude-duet) | Anthropic help centre |
| [S] | [Claude Duet safety, privacy and security](https://claude.com/resources/articles/claude-duet-safety-privacy-and-security) | Anthropic |
| [C] | [Get started with custom connectors using remote MCP](https://support.claude.com/en/articles/11175166-get-started-with-custom-connectors-using-remote-mcp) | Anthropic help centre |
| [U] | [Use connectors to extend Claude's capabilities](https://support.claude.com/en/articles/11176164-use-connectors-to-extend-claude-s-capabilities) | Anthropic help centre |
| [R] | [Automate work with scheduled tasks](https://code.claude.com/docs/en/routines) (formerly routines) | Claude Code docs |
| [B] | [calebgrimes/claude-duet-bridge](https://github.com/calebgrimes/claude-duet-bridge) | Third party, not primary |

I read the pages through a fetch tool that summarises. Quoted sentences were returned as verbatim, but check the page before relying on exact wording.

## What it is

- A real Anthropic product, announced in October 2026 as a research preview. Press coverage dates the announcement to 21 October 2026 ([MacRumors](https://www.macrumors.com/2026/10/21/anthropic-claude-duet/)); I did not confirm the date on an Anthropic page.
- A proactive agent in its own app, separate from the Claude app. It "comes to you with what needs your attention, completes tasks you ask of it, keeps working even when you step away, and checks with you before it acts on your behalf" [A].
- It runs on "its own computer in the cloud" and keeps working after the app is closed [H]. For sites with no connector it drives its own cloud browser, which the user cannot watch or take over [H].
- It runs on Claude Opus 5.5 with no model choice [H].
- It uses the Claude account's memory, skills and connectors from the first message [H].

## Plans and availability

- Research preview by waitlist for Pro, Max and Ultra subscribers in the US. Team and Enterprise are not included yet [H] [P].
- Standalone iOS and Android apps, plus claude.ai [A] [P]. Setup happens on the phone [H].
- No separate price during the preview. It draws on the plan's five-hour session and weekly limits at the same rate as chat, and background work counts too [H].

## What triggers it

Three things, all documented:

1. **A message from the user**, typed or spoken, in one continuing thread or in separate channels that share memory [H].
2. **A morning brief** built from the connected apps [A] [H].
3. **Periodic background checks.** "Claude Duet checks your connected accounts every few hours" [A]. The help article says "at set intervals, so something urgent can arrive between checks" [H].

The user can tell it what to report and how often [A]. The safety article also speaks of "routines that run while you are away" [S], and the product page shows a dashboard that refreshes at 5:30 AM [P], so recurring jobs exist in some form.

What I could not find documented:

- Any event trigger: a webhook, an API call, or a push from an outside system that wakes Duet. **Unconfirmed, and probably absent.** The third-party bridge README states "Claude Code cannot wake Duet" [B].
- How a recurring job is defined, its minimum interval, or whether the check interval is configurable beyond "how often".

So Duet is itself a poller. Its proactivity comes from Anthropic running the schedule and pushing a notification to the phone, not from reacting to events.

## What it can reach

- **Gmail: yes.** Named as a supported connector, with Google Calendar, Google Drive, Slack, QuickBooks, HubSpot, Docusign and Calendly [H]. The morning brief is built from email and calendar [H].
- **Connectors in general:** "The apps you have connected to Claude carry over to Claude Duet, and switching an app off in one place switches it off in both" [S]. Anthropic states it works with over 6,000 connectors and plugins [A]. "Some connectors, such as Slack, work with limits in Claude Duet" [H].
- **GitHub: unconfirmed.** No Duet page names GitHub. A GitHub connector exists for Claude [U], and connected apps carry over [S], so it likely works, but nobody at Anthropic has written that down.
- **Custom remote MCP connectors: unconfirmed.** No Duet page mentions custom connectors or MCP. The custom connector article lists Claude, Cowork and Claude Desktop as the surfaces, and does not list Duet [C]. The carry-over statement [S] suggests they would appear. A third-party project adds a custom connector in claude.ai settings and uses it from Duet [B], which is evidence it works in conversation. That same README says "Duet's background checks may or may not use custom connectors" [B]. Whether the morning brief and background checks call a custom connector is the open question that matters most for this project.
- If custom connectors do work, the server must be public: Claude connects "from Anthropic's cloud infrastructure, rather than from your local device" [C]. Duet could reach the VPS replica and never the laptop replica.
- **Not reachable:** local files, and most projects. "It can't see all of your projects or the files on your computer, and it can read your work in Claude but can't change it" [H].

## Running unattended

- Yes for reading, drafting and reporting. It runs in the cloud with the app closed, and background routines run "while you are away" [S] [H].
- Not for consequential writes. Before it sends a message, pays, signs or deletes, it shows the action and waits for approval [A] [S]. Background routines "have the same safeguards" [S].
- A separate automated check runs alongside each action, outside the working model [S]. Whether a custom connector's write tools (file a task, mark done) pass that check without a prompt is **unconfirmed**. The bridge README sets per-tool approval in claude.ai connector settings [B], which suggests the usual per-tool permission settings apply.

## Limits

- US-only waitlist preview; behaviour may change [H].
- Polling gap: urgent items can arrive between checks [H].
- Shares plan usage limits; background checks spend them [H] [A]. Heavy Duet use leaves less for Claude Code sessions.
- It may misread a thread or misjudge urgency [A].
- No model choice, no phone calls or texts, no securities trading or moving money between accounts [H].
- Prompt injection: it reads email and web pages written by others. Anthropic says its safeguards "will occasionally miss something" [S]. A task-writing connector exposed to Duet inherits that risk.
- No documented way for an outside system to trigger it.

## How it could fit the task system

**As a second client of the same MCP server.** If the VPS exposes the task system as a remote MCP connector for the Claude chat anyway, Duet may get it for free. Duet would then be the capture and notification surface on the phone: "add a task", "what is due", and a morning brief that includes open tasks. This needs no new architecture, only the public MCP endpoint already implied by the phone path.

**As a proactive layer over the sweep.** Duet already reads Gmail every few hours and pushes notifications. With the task connector attached, its background check could file tasks from mail. This overlaps the sweep, and it has two weaknesses: the schedule and prompt are Anthropic's, not ours, and custom connector use in background checks is unconfirmed.

**Not as a replacement for the sweep.** The fixed input says the sweep marks tasks done from linked-thing state, attributed and revertible. That needs a prompt we control, a known cadence, and GitHub access. Duet documents none of those.

**The stronger proactive option is Claude Code scheduled tasks**, formerly routines, also on the subscription [R]:

- Available on Pro, Max, Ultra, Team and Enterprise [R].
- Triggers: a schedule (no more often than hourly), an HTTP POST to the task's own endpoint with a bearer token, and GitHub events (pull request and release events) [R].
- Runs on Anthropic's cloud with the laptop closed, with a saved prompt we write [R].
- All connected claude.ai connectors are included by default, and a run can write through them [R]. A user report says custom connectors could not be attached to a routine ([claudeissues.com 63233](https://claudeissues.com/issue/63233-custom-mcp-connectors-not-attachable-to-scheduled-routines-no-uuid-discovery-pat)); not a primary source, current state unknown, worth a prototype.
- Sessions start in auto mode, so most actions do not wait for approval [R].
- Limits: 100 scheduled runs per hour per account, 30 API fires per hour per task, plus normal subscription usage [R].

The API trigger changes the fixed input slightly. The server still holds no model access, but it can hold a bearer token that starts a Claude session. A .NET server that notices something (a webhook from GitHub, a due date passing) could fire a run. That gives event-driven behaviour that Duet does not offer.

## Recommendation

1. Keep the scheduled sweep as the MVP mechanism, and build it as a Claude Code scheduled task rather than on Duet.
2. Treat Duet as an optional extra client. Design the MCP server so that any Claude surface can use it, with nothing Duet-specific.
3. Run two cheap checks on the user's own Duet account before the topology decision:
   - Does a custom connector added in claude.ai appear in Duet, and does a write tool run without an approval card?
   - Does Duet call that connector during a background check or the morning brief? Leave a marker task and see whether the brief mentions it.
4. Consider a ticket for the API trigger: whether the server should fire sweep runs on events.

## Unconfirmed, in one place

- Custom remote MCP connectors working in Duet at all (third-party evidence only).
- Custom connectors being used in Duet's background checks and morning brief.
- GitHub connector working in Duet.
- Whether Duet's approval rules gate writes through a custom connector.
- How Duet routines are defined, and their minimum interval.
- Absence of any external trigger for Duet (no documentation either way; one third-party statement).
- The announcement date (press only).
