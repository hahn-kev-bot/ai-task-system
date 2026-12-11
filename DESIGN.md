---
name: AI Tasks
description: A one-person task board that reads like a control desk; Claude organises, the board shows it.
colors:
  ink: "#121212"
  ground: "#f3f1ec"
  side: "#fbfaf6"
  panel: "#fffefb"
  white: "#ffffff"
  muted: "#5b574f"
  ink-soft: "#3f3c36"
  rule: "#e4e0d6"
  stroke-soft: "#b9b4a9"
  hover-wash: "#ece9e1"
  pill: "#55524c"
  red: "#d42a1e"
  focus: "#1f57d6"
  sky: "#cfe0fb"
  peach: "#fcd9c4"
  lavender: "#ddd3fa"
  butter: "#f8e7a6"
  mint: "#cdebd5"
  rose: "#f6cfd8"
  sky-card: "#d7e6fc"
  peach-card: "#fde6d8"
  lavender-card: "#e8e1fc"
  butter-card: "#fbf0c6"
  mint-card: "#dcf1e2"
  rose-card: "#fadde4"
typography:
  display:
    fontFamily: "Segoe UI Variable Text, Segoe UI, system-ui, -apple-system, sans-serif"
    fontSize: "clamp(1.5rem, 2.6vw, 2rem)"
    fontWeight: 800
    lineHeight: 1.15
    letterSpacing: "-0.02em"
  headline:
    fontFamily: "Segoe UI Variable Text, Segoe UI, system-ui, -apple-system, sans-serif"
    fontSize: "1.08rem"
    fontWeight: 750
    lineHeight: 1.45
  body:
    fontFamily: "Segoe UI Variable Text, Segoe UI, system-ui, -apple-system, sans-serif"
    fontSize: "1rem"
    fontWeight: 400
    lineHeight: 1.45
  body-sm:
    fontFamily: "Segoe UI Variable Text, Segoe UI, system-ui, -apple-system, sans-serif"
    fontSize: "0.85rem"
    fontWeight: 400
    lineHeight: 1.45
  label:
    fontFamily: "Segoe UI Variable Text, Segoe UI, system-ui, -apple-system, sans-serif"
    fontSize: "0.74rem"
    fontWeight: 700
    lineHeight: 1.45
    letterSpacing: "0.07em"
  button:
    fontFamily: "Segoe UI Variable Text, Segoe UI, system-ui, -apple-system, sans-serif"
    fontSize: "1rem"
    fontWeight: 600
    lineHeight: 1.45
rounded:
  xs: "4px"
  sm: "6px"
  md: "8px"
  lg: "10px"
  xl: "12px"
  card: "14px"
spacing:
  xs: "0.35rem"
  sm: "0.6rem"
  md: "0.85rem"
  lg: "1.1rem"
  xl: "1.4rem"
  section: "1.5rem"
  page: "2rem"
components:
  button-primary:
    backgroundColor: "{colors.ink}"
    textColor: "{colors.white}"
    typography: "{typography.button}"
    rounded: "{rounded.lg}"
    padding: "0.45rem 1.05rem"
    height: "2.75rem"
  button-primary-hover:
    backgroundColor: "#2c2c2c"
  button-secondary:
    backgroundColor: "{colors.white}"
    textColor: "{colors.ink}"
    typography: "{typography.button}"
    rounded: "{rounded.lg}"
    padding: "0.45rem 1.05rem"
    height: "2.75rem"
  button-secondary-hover:
    backgroundColor: "#f4f2ec"
  capture-input:
    backgroundColor: "{colors.white}"
    textColor: "{colors.ink}"
    typography: "{typography.body}"
    rounded: "{rounded.lg}"
    padding: "0.5rem 0.8rem"
    height: "2.75rem"
  header-card:
    backgroundColor: "{colors.sky-card}"
    textColor: "{colors.ink}"
    rounded: "{rounded.card}"
    padding: "1.35rem 1.4rem"
  panel:
    backgroundColor: "{colors.panel}"
    textColor: "{colors.ink}"
    rounded: "{rounded.card}"
    padding: "1.1rem 1.4rem 0.6rem"
  nav-item:
    backgroundColor: "{colors.side}"
    textColor: "{colors.ink}"
    rounded: "{rounded.lg}"
    padding: "0.35rem 0.6rem"
    height: "2.6rem"
  nav-item-hover:
    backgroundColor: "{colors.hover-wash}"
  nav-item-active:
    backgroundColor: "{colors.ink}"
    textColor: "{colors.white}"
  tile:
    textColor: "{colors.ink}"
    rounded: "{rounded.sm}"
    size: "1.6rem"
  tile-big:
    backgroundColor: "{colors.white}"
    textColor: "{colors.ink}"
    rounded: "{rounded.xl}"
    size: "3.6rem"
  badge-overdue:
    backgroundColor: "{colors.red}"
    textColor: "{colors.white}"
    rounded: "{rounded.md}"
    padding: "0.05rem 0.5rem"
  pill-stage:
    backgroundColor: "{colors.white}"
    textColor: "{colors.ink-soft}"
    rounded: "{rounded.md}"
    padding: "0 0.5rem"
  tag:
    textColor: "{colors.ink-soft}"
    rounded: "{rounded.sm}"
    padding: "0 0.4rem"
  checkbox:
    backgroundColor: "{colors.white}"
    rounded: "{rounded.sm}"
    size: "1.4rem"
  checkbox-checked:
    backgroundColor: "{colors.ink}"
---

# Design System: AI Tasks

## Overview

**Creative North Star: "The Control Desk"**

AI Tasks is a board for one person, read on a laptop and a phone in equal measure. It reads like a control desk: where you are sits at the top in a coloured header card with the capture field inside it, and everything below is a plain outlined panel. The material is paper and ink: a warm grey ground, off-white and white surfaces, and heavy near-black outlines that do the work shadows would do elsewhere. Colour is spent on identity, not decoration. Every area and project owns one pastel tone and one letter, so a glance at a tile or the header card says where you are.

Density is moderate and calm. Rows are full-width, separated by hairline rules, with the title on top and small meta (due date, where it lives, tags, links) underneath. The interface does little editing itself: capture, check off, read. Controls are few and large, and the one loud colour, red, is reserved for things that are late.

The direction was pinned by a reference screenshot of another tool the owner likes (warm grey ground, lettered tiles, a pale coloured header card, white panels with heavy black outlines, black primary button, red count badges, outlined pills). It rejects the category default of a centred single column of soft, shadowed cards.

**Key Characteristics:**
- Warm grey ground, off-white sidebar split from the main column by a 2px black rule.
- White panels with heavy near-black outlines (2.5px) and generous corners (14px); no shadows anywhere.
- Pastel lettered tiles give every area and project a stable colour; the header card takes that colour.
- Black is the selection colour and the primary action colour.
- Red only for overdue: badges and late due dates.
- System sans throughout, with weight (600 to 800) carrying hierarchy.

## Colors

A paper-and-ink neutral base, one alarm red, one focus blue, and a family of six pastel identity tones, each with a paler card variant.

### Primary
- **Desk Ink** (`ink`): the near-black of every outline, all body text, the selected nav item, the primary button and a checked checkbox. It is the system's only strong colour at rest.

### Secondary
- **Overdue Red** (`red`): overdue count badges (sidebar, the phone's due now title and menu, Overdue panel) and the "Was due" / "Due yesterday" text on late rows. Also the sync line's error state. Nothing else.
- **Focus Blue** (`focus`): the 3px focus ring on every focusable element. Never used as fill or text.

### Tertiary: identity tones
Six pastels, assigned to each area and project by a stable hash of its id: **Sky** (`sky`), **Peach** (`peach`), **Lavender** (`lavender`), **Butter** (`butter`), **Mint** (`mint`), **Rose** (`rose`). The full tone fills a tile. Each has a paler `-card` sibling (`sky-card` and so on) that fills the header card when that area or project is selected. Fixed views use fixed tones: Due now is Sky, Inbox is Butter.

### Neutral
- **Warm Ground** (`ground`): the page background behind panels; also the browser theme colour.
- **Sidebar Paper** (`side`): sidebar.
- **Panel White** (`panel`): panel fill, a hair warmer than pure white.
- **Pure White** (`white`): inputs, secondary buttons, the big header tile, pills, unchecked checkboxes: anything that sits on a coloured or panel surface and must read as a control.
- **Muted Stone** (`muted`): secondary text: counts, meta, notes, empty states, nav group labels.
- **Soft Ink** (`ink-soft`): header subtitle, capture note, pill and tag text, where muted is too light on a pastel.
- **Hairline** (`rule`): 1px row dividers, the sync line's top rule, empty pipeline stage outlines.
- **Soft Stroke** (`stroke-soft`): tag outlines and the resting underline of meta links.
- **Hover Wash** (`hover-wash`): nav item hover.
- **Pill Grey** (`pill`): stage pill outline.

### Named Rules
**The Red Means Late Rule.** Red appears only when something is overdue or sync has failed. A screen with nothing late has no red on it.

**The Tone Is Identity Rule.** A pastel tone always belongs to an area, project or fixed view and follows it everywhere: tile, header card, small tile in row meta and pipelines. Never pick a tone for decoration, and never give one thing two tones.

**The Black Selects Rule.** Selection and the primary action are filled Desk Ink with white text. Blue is focus only, never selection.

## Typography

**Display Font:** Segoe UI Variable Text (with Segoe UI, system-ui, -apple-system, sans-serif)
**Body Font:** the same stack
**Label/Mono Font:** none distinct; numbers use `tabular-nums` where they count.

**Character:** One plain system sans, made to feel deliberate by heavy weights on headings (750 to 800) and a slight negative tracking on the view title.

### Hierarchy
- **Display** (800, clamp 1.5rem to 2rem, 1.15, -0.02em): the view title in the header card, one per screen.
- **Headline** (750, 1.08rem): panel titles.
- **Body** (400, 1rem / 16px, 1.45): task titles, captured text, nav labels (1.02rem in the sidebar).
- **Body Small** (400, 0.85rem): row meta, counts, sync line, notes (0.87rem). Late and today due dates step up to 700 and 650.
- **Label** (700, 0.74rem, 0.07em, uppercase): sidebar group headings (area names) and pipeline stage names. Short, single words.
- **Button** (600, 1rem): button text; badges and pills use 0.8 to 0.82rem at 650 to 750.

### Named Rules
**The Weight Not Size Rule.** Hierarchy comes from weight and outline, not from big size jumps. Only the view title goes above 1.1rem.

**The Pivot Exception.** On the phone, pivot titles are huge on purpose: 2.75rem, 750 weight, lowercase, tight tracking, after the Zune and Windows Phone pivot. They are the navigation, not decoration: the current one in full ink, the neighbours faded and cut off at the screen edge to show there is more to swipe to. Nothing else on the phone grows past 1.1rem except a task page's title (1.85rem).

## Layout

Desktop is a two-column grid: a 19rem sticky sidebar (full viewport height, scrolls on its own) and a main column with fluid side padding (`clamp(1rem, 3vw, 2.5rem)`), 2rem top padding, capped at 74rem wide. Main stacks its sections with a 1.5rem gap: the header card first, then panels. Within the Due now view the panel order is fixed by urgency: Overdue (only when there is any), Today, Next 7 days. In an area view, panels holding something overdue or due today rise to the top.

Below 52rem the phone shell replaces the desktop one entirely, built for one thumb. It follows Zune's three rules: sideways swipes move between views of one level (a pivot), a tap goes down a level, Back goes up. Never two pivots on one screen. Pivots loop, and a swipe works anywhere on the screen, titles and header included; nothing in the header scrolls sideways, so nothing competes with the swipe. It installs as a standalone web app (manifest and icons in `wwwroot`).
- **Levels:** the top pivot is due now · activity · inbox. An area is a pivot of "everything" then its projects, most urgent first; the screen's background takes each project's tone as you swipe. A task opens as a page of its own (Mark done, due, links, notes), with no pivot.
- **Header:** a small uppercase crumb (tile and area), the pivot titles, and for a project on a workflow a row of stage chips with the current one filled black, centred and faded at the edges; it shows where the project is and does not scroll or take taps.
- **Dock:** a black bar at the bottom: Back (below the top level), the capture field, the menu button. Tapping the field opens a composer in place (Cancel, an (i) button that shows what happens to a capture in a small bubble, Send in Butter; only an error shows in the row itself); inside a project the capture is sent as "In the context of the X project: …", and the composer says so.
- **Two switches**, kept per device on the menu's Settings page: titles at the top or bottom, and lists starting at the top or the bottom (bottom reverses the list so the first item sits nearest the thumb). Short lists under bottom titles sit down by the dock.

Spacing rhythm runs on small rem steps: 0.35rem and 0.6rem inside controls, 0.85rem between a checkbox and its row, 1.1 to 1.4rem for card padding, 1.5rem between sections. Touch targets are at least 2.6rem (nav items) and 2.75rem (buttons, input, menu button).

## Elevation & Depth

The system is flat. There are no box-shadows. Depth is drawn, not lit: heavy near-black outlines separate panels and controls from the ground, and tonal steps (warm ground, off-white sidebar, white panel, pure-white control) layer surfaces. The only overlay, the phone menu, separates itself with a translucent ink scrim (`rgb(18 18 18 / .35)`) and its own black edge rule.

### Named Rules
**The Outline Is The Shadow Rule.** If something needs to stand off the surface, give it an Ink outline, not a shadow. Containers and primary controls use 2.5px; tiles, the sidebar edge and small chips use 2px; tags use 1.5px in Soft Stroke.

## Shapes

Rounded rectangles everywhere, with the radius stepping up with the element's size: 4px for the small tile in row meta, 6px for tiles, checkboxes and tags, 8px for badges and pills, 10px for buttons, the input, nav items and pipeline stages, 12px for the big header tile, 14px for header cards and panels. Circles appear only as dots: the sync status dot and the dot inside an overdue badge. Rows are not boxed; a 1px Hairline rule between them is the only divider.

## Components

### Buttons
Few, large and firmly outlined.
- **Shape:** gently rounded (10px), 2.5px Ink outline, minimum height 2.75rem.
- **Primary:** filled Desk Ink, white text, 600 weight, with a leading arrow icon. Used once per screen, for Capture.
- **Hover / Focus:** primary lightens to #2c2c2c; secondary washes to #f4f2ec. Focus is the global 3px Focus Blue ring, 2px offset.
- **Disabled:** secondary buttons drop to 45% opacity. The primary button stays solid black even when it can't act (Capture with an empty field does nothing), so the black button is always visible, as in the reference.
- **Secondary:** white fill, same outline. Used for project links in the header card (a folder, a document, an email thread), each with a leading icon.

### Chips
- **Overdue badge:** Overdue Red fill, white tabular number, 2px Ink outline, 8px corners, a small white dot before the number. Appears in the sidebar, the Overdue panel head, and on the phone beside the due now title and in the menu (without the dot).
- **Stage pill:** white fill, 2px Pill Grey outline, Soft Ink 650 text, 8px corners. Shows a project's workflow stage (for example "Proposal").
- **Tag:** no fill, 1.5px Soft Stroke outline, 6px corners, Soft Ink text, in row meta.

### Cards / Containers
- **Header card:** the signature container. Takes the selected area's or project's `-card` tone (Sky card by default), 2.5px Ink outline, 14px corners, 1.35rem / 1.4rem padding. Holds the big tile, the view title and a one-line summary (for example "3 overdue · 2 due today"), project link buttons on the right, then the capture form across its full width. Its background eases between tones over 0.35s.
- **Panel:** Panel White, 2.5px Ink outline, 14px corners, 1.1rem / 1.4rem padding. A head row (optional tile, title, then muted extras such as a stage pill, a client name or links), then rows or an empty-state sentence.
- **Shadow Strategy:** none; see Elevation & Depth.

### Inputs / Fields
- **Capture field:** a textarea that starts one line tall (2.75rem) and grows to 10rem. White fill, 2.5px Ink outline, 10px corners. Enter submits, Shift+Enter adds a line. The placeholder is a plain instruction ("Capture anything. Claude sorts it later.", shortened on narrow screens).
- **Focus:** the global Focus Blue ring at 1px offset.
- **Result line:** a Soft Ink sentence under the form, a polite status region: success says where the capture went, failure says why and that the text is still there.

### Navigation
- **Sidebar:** Sidebar Paper with a 2px Ink rule on its right. Brand at the top (a Sky tile and the name), then Due now and Inbox, then one group per area: an uppercase Label heading, an "Everything in" item, and its projects. Each item is a glyph or tile, a label that truncates, and a muted count or, for overdue, a red badge.
- **States:** hover washes to Hover Wash; the current page fills Desk Ink with white text and a lighter count.
- **Sync line:** pinned to the sidebar foot above a Hairline rule: a green dot and "Synced ... ago", a grey dot when local only, red dot and text on error.
- **Phone menu:** a white card that rises over the dock and covers it, so the capture field can't be hit by mistake. It is itself a pivot, one page per area, each a dense list of project rows (tile, name, then a red overdue count or the next due day) ending in "Everything in X"; it opens on the area you're in. Under the list sit the sync line and a quiet "Settings" link, which swaps the list for a settings page (the two layout switches, with a way back to the menu). In the dock's place a black bar holds due now · activity · inbox and a Butter close button exactly where the menu button was. Escape and the scrim also close it.
- **Activity:** the change history read back as sentences, newest first, grouped by day, each entry saying who (You, Claude, Claude's sweep) and when, plus Claude's reason when it gave one. Read-only for now; Undo is not built.

### Task row
The core repeating unit. A 1.4rem checkbox (2.5px Ink outline, 6px corners, white; checked fills Ink and draws a white tick with a short scale-in), then the title in body type, then a meta line in Body Small: the due label (red and bold when late, Ink and semibold today), where the task lives (small tile and name), tags, and source links. Notes, when present, sit below in muted text. A completed row strikes the title through and greys it, and stays visible until the next reload so a slip can be undone.

### Identity tile
A small square with the first letter of the area or project, 800 weight, on its pastel tone with an Ink outline. Three sizes: 1.15rem in row meta and pipelines, 1.6rem in the sidebar and panel heads, 3.6rem (white fill, 12px corners, 2.9rem on phones) in the header card. Fixed views put a line icon in the tile instead of a letter.

### Pipeline
For areas with projects on a workflow, a panel of stage columns (auto-fit, min 7.5rem). Empty stages are outlined in Hairline; a stage holding projects gets an Ink outline and white fill and lists them with small tiles. On a project page the same component shows that project's stages, with the current one outlined and carrying a "Here for N days" pill; on phones it becomes a wrapping chip row with the current stage filled black.

## Do's and Don'ts

### Do:
- **Do** outline every container and primary control in Desk Ink (2.5px) and keep surfaces flat.
- **Do** give every new area, project or fixed view a tone from the six pastels and use it consistently for its tile and header card.
- **Do** put the capture field inside the header card on every view, so capture is one step away on both devices.
- **Do** keep red for overdue and sync errors only.
- **Do** keep touch targets at 2.6rem or more and the 3px Focus Blue ring on everything focusable.
- **Do** honour `prefers-reduced-motion`; motion is limited to short colour, scale and slide transitions on the `cubic-bezier(.2, .8, .2, 1)` curve.

### Don't:
- **Don't** add box-shadows or soft floating cards; depth is outline and tone.
- **Don't** centre the board in a single narrow column of soft cards.
- **Don't** use a pastel tone as decoration or give one thing two tones.
- **Don't** use blue for selection; selection is black.
