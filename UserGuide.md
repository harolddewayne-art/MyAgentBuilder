# MyAgentBuilder — User Guide

**Version:** 1.0  
**Platform:** Windows 10/11, .NET 8, Visual Studio Enterprise 2022/2026  
**AI Backend:** Anthropic Claude (claude-sonnet-4-6)

---

## Table of Contents

1. [What MyAgentBuilder Does](#1-what-myagentbuilder-does)
2. [Prerequisites](#2-prerequisites)
3. [Getting Your Anthropic API Key](#3-getting-your-anthropic-api-key)
4. [Building and Running](#4-building-and-running)
5. [Interface Overview](#5-interface-overview)
6. [Left Panel — Configuration](#6-left-panel--configuration)
7. [Right Panel — Output Tabs](#7-right-panel--output-tabs)
8. [Running a Workflow — Step by Step](#8-running-a-workflow--step-by-step)
9. [The Six-Step Workflow Explained](#9-the-six-step-workflow-explained)
10. [Expert Lifecycle](#10-expert-lifecycle)
11. [Saving Your Work](#11-saving-your-work)
12. [Scaffold Project and AI Config Files](#12-scaffold-project-and-ai-config-files)
13. [Using AI Config Files in Other Tools](#13-using-ai-config-files-in-other-tools)
14. [Tips for Better Results](#14-tips-for-better-results)
15. [Keyboard Shortcuts](#15-keyboard-shortcuts)
16. [Troubleshooting](#16-troubleshooting)

---

## 1. What MyAgentBuilder Does

MyAgentBuilder is a Windows desktop application that assembles a **professional AI development team** and runs them through a complete SDLC workflow to bootstrap any new software project. You describe what you want to build; the team produces:

- A UI/UX architecture specification
- A phased development roadmap
- An executive summary
- A Technical Design Document (TDD)
- Production-quality source code in your chosen language
- A security audit with remediation
- An end-user guide

All output is viewable in dedicated tabs and can be exported into a full project scaffold that includes AI configuration files for Claude Code, GitHub Copilot, ChatGPT, Gemini, and any other AI tool — so the professional team context persists across every future session on that project.

---

## 2. Prerequisites

| Requirement | Minimum Version |
|---|---|
| Windows | 10 (64-bit) or 11 |
| .NET SDK | 8.0 |
| Visual Studio | 2022 or 2026 (any edition; Enterprise recommended) |
| Anthropic API Key | Active account at console.anthropic.com |
| Internet connection | Required during workflow (API calls to api.anthropic.com) |

NuGet packages restore automatically on build. No additional installation is required.

---

## 3. Getting Your Anthropic API Key

1. Open a browser and go to **console.anthropic.com**
2. Sign in or create an account
3. In the left sidebar, click **API Keys**
4. Click **Create Key**, give it a name (e.g., `MyAgentBuilder`), and copy it
5. Store it somewhere safe — you will paste it into the app each session

> **Security note:** Your API key is never stored to disk by this application. It is held in memory for the duration of the session only and sent directly to `api.anthropic.com` over HTTPS. If you prefer not to paste it each time, see [Pre-filling the key from an environment variable](#pre-filling-the-key-from-an-environment-variable) in the Troubleshooting section.

---

## 4. Building and Running

### From Visual Studio

1. Open `MyAgentBuilder.slnx` in Visual Studio
2. Select **Build → Build Solution** (or press `Ctrl+Shift+B`)
3. Press `F5` to run with debugger, or `Ctrl+F5` to run without

### From the command line

```powershell
cd "C:\Users\harol\VSE Projects\MyAgentBuilder"
dotnet build
dotnet run
```

The application opens centered on your primary monitor at 1220 × 720 pixels (resizable, minimum 880 × 600).

---

## 5. Interface Overview

The window is split into two panels separated by a draggable divider.

```
┌─────────────────────────┬──────────────────────────────────────────────┐
│  LEFT — Configuration   │  RIGHT — Output Tabs                         │
│                         │  [ Team ][ Console ][ Code ][ Exec Summary ] │
│  API Key                │  [ Roadmap ][ Design Doc ][ Security ]       │
│  Project Name           │  [ User Guide ]                              │
│  Project Goal           │                                              │
│  Language               │  (tab content area)                          │
│  Project Type           │                                              │
│  Optional Experts       │                                              │
│  ─────────────────────  │                                              │
│  [ Launch ] [ Cancel ]  │                                              │
│  [ Save Code ] [Scaffold│                                              │
│  ████░░░░░  Progress    │                                              │
│  Status: Idle           │                                              │
└─────────────────────────┴──────────────────────────────────────────────┘
```

Drag the gray divider bar left or right to resize either panel.

---

## 6. Left Panel — Configuration

All settings are in the left panel, which scrolls vertically if the window is short.

### Anthropic API Key

Paste your `sk-ant-...` key here. The field masks the key by default.

- **Show button** — toggle next to the field reveals the key as plain text. Clicking it again re-masks it.

The key is validated when you click Launch. If the field is empty, the workflow will not start.

### Project Name

A short identifier for this project, e.g. `InvoiceProcessor` or `CustomerPortal`.

- Used as the folder name when scaffolding
- Written into all AI configuration files
- Appears in document headers

If left blank, scaffold output defaults to `GeneratedProject`.

### Project Goal

Write a clear description of what the application should do. This is the primary input that drives all six workflow steps.

**Good example:**
> A Windows desktop application for EDI transaction monitoring. It should receive X12 850 purchase orders, validate them against trading partner rules, display exceptions in a sortable grid, and allow manual approval or rejection with an audit trail.

**Poor example:**
> EDI app

The more specific the goal, the higher quality the output across all steps.

### Development Language

Choose the primary language for code generation.

| Option | File Extension |
|---|---|
| C++ | .cpp |
| C# | .cs |
| C | .c |
| Python | .py |
| PowerShell | .ps1 |
| JavaScript | .js |
| Java | .java |
| TypeScript | .ts |
| Go | .go |
| Rust | .rs |

This selection also influences the Principal Engineer's specialty and behavioral constraints, the .gitignore template, and the C# project file generation during scaffold.

### Project Type

Affects UI architecture planning, engineer specialization, and scaffold output.

| Option | Effect |
|---|---|
| Windows Desktop Application | WPF/.NET desktop focus; UX architect plans desktop-first layout |
| Console EXE | CLI UX focus; engineer targets terminal I/O |
| Dynamic Link Library (DLL) | Security engineer focuses on API fuzzing and ABI regression |
| Web Application | UX architect plans responsive/SPA patterns |
| REST API | API contract design emphasized in TDD |
| Script / Single File | Lightweight, minimal structure |

### Optional Domain Experts

Check any that are relevant to your project. These experts join the core team and contribute domain-specific knowledge to the roadmap, TDD, and code generation.

| Expert | When to use |
|---|---|
| EDI Standards Expert | Projects involving ANSI X12 or EDIFACT interchange |
| SEF Data Specialist | Projects using Standard Exchange Format templates |
| BOTS EDI Mapping | Python BOTS engine configuration and mapping tables |
| QA Analyst | When formal test plans and acceptance criteria are required |
| DevOps / CI-CD Engineer | When the project needs pipeline, containerization, or deployment guidance |
| Database Architect | When schema design, indexing, or data migration are in scope |

Hover over any checkbox to see a tooltip describing the expert's specialty.

### Launch and Cancel

- **Launch (Alt+L)** — validates the API key, assembles the team, and starts the six-step workflow. The button is disabled while a workflow is running.
- **Cancel (Alt+C)** — sends a cancellation signal to the running workflow. The current AI call completes before the workflow stops; the app does not force-terminate mid-response.

### Save Code

Saves the generated source code to a file you choose. Prompts a standard Save dialog pre-filled with the project name and the correct extension for the selected language. Available after a workflow completes.

### Scaffold Project

Creates a complete project directory structure in a folder you choose. See [Section 12](#12-scaffold-project-and-ai-config-files) for the full list of files generated.

### Progress Bar and Status

- The progress bar fills from 0% to 100% as workflow steps complete
- The status label shows the current step description
- Both reset to idle when the workflow finishes or is cancelled

---

## 7. Right Panel — Output Tabs

### Team

A live DataGrid showing every expert on the team and their current status. Updates in real time as the workflow progresses.

| Column | Description |
|---|---|
| Role | Expert's title |
| Status | Current lifecycle state (see below) |
| Specialty | Area of expertise |

**Status colors:**
- **Green / bold** — Active: expert is currently working
- **Blue / bold** — Re-engaged: expert has been called back for another phase
- **Gray** — Released: expert's services are no longer needed for now
- **Normal** — Standby: assembled and waiting

### Console

A scrolling log of all system events, step transitions, expert status changes, and abbreviated AI response previews. Useful for monitoring workflow progress and diagnosing issues.

### Code

A syntax-highlighted preview of the generated source code. Keywords are shown in blue, comments in green. The view updates after each code generation iteration in Step 5.

### Exec Summary

The executive summary produced by the Technical Writer in Step 4. Written for a non-technical audience — covers business objective, target users, key capabilities, technology stack, and success criteria.

### Roadmap

The phased development roadmap produced by the Project Manager in Step 3. Formatted in Markdown with numbered phases, each containing objectives, tasks, dependencies, security checkpoints, and Definition of Done criteria.

### Design Doc

The Technical Design Document (TDD) produced by the Technical Writer in Step 4. Covers system architecture, component design, data models, API contracts, error handling strategy, security controls, testing approach, and deployment considerations.

### Security

The security audit report produced by the Application Security Engineer in Step 5. Lists vulnerabilities found (OWASP category, severity, exploit scenario, remediation) or confirms `PASSED` with a security attestation if no significant issues were found.

### User Guide

The end-user guide for the generated application, produced by the Technical Writer in Step 6. Covers installation, first-run configuration, feature walkthroughs, error resolution, and a troubleshooting FAQ.

---

## 8. Running a Workflow — Step by Step

1. **Enter your API key** in the Anthropic API Key field. Click **Show** to verify it if needed.
2. **Enter a Project Name** — keep it short, no spaces (e.g., `MyNewApp`).
3. **Describe your goal** in the Project Goal box. Be as specific as possible.
4. **Select your language** from the Development Language dropdown.
5. **Select your project type** from the Project Type dropdown.
6. **Check any optional experts** relevant to your domain.
7. Click **Launch**.
8. Watch the **Team tab** — experts will transition through Standby → Active → Released as each phase completes.
9. Watch the **Console tab** for live step-by-step progress.
10. When the progress bar reaches 100% and status shows "Idle", all output tabs are populated.
11. Review each tab — **Exec Summary**, **Roadmap**, **Design Doc**, **Security**, **User Guide**, **Code**.
12. Click **Save Code** to export the source file, or **Scaffold Project** to create the full project structure.

A typical workflow takes 3–8 minutes depending on project complexity and API response times.

---

## 9. The Six-Step Workflow Explained

### Step 1 — Expert Assembly (no AI call)

The team is assembled based on your selections. Core experts are always included:

- **Principal [Language] Engineer** — code generation, architecture
- **Senior UX/UI Architect** — UI planning
- **Application Security Engineer** — vulnerability review
- **Technical Project Manager** — roadmap planning
- **Senior Technical Writer** — all documents

Any checked optional experts are added. All experts appear in the Team tab with **Standby** status. A manifest listing every expert's role, specialty, and behavioral constraints is compiled and passed to every subsequent step.

### Step 2 — UI Architecture (UX Architect active)

The UX/UI Architect designs the application's interface. Output covers component hierarchy, navigation flows, key screens, input management, error states, and accessibility. Result appears in the Roadmap tab as input context, and is referenced by code generation.

The UX Architect is **Released** after this step.

### Step 3 — Phased Roadmap (Project Manager active)

The Technical Project Manager produces a milestone roadmap using the expert manifest and UI design as inputs. Each phase names the responsible expert, lists deliverables and dependencies, and marks required security review checkpoints.

The Project Manager is **Released** after this step.

### Step 4 — Design Documents (Technical Writer active)

Two documents are produced sequentially:

1. **Executive Summary** — high-level overview for stakeholders
2. **Technical Design Document** — detailed architecture reference for developers

Both are written using all prior outputs as context. The Technical Writer is **Released** after this step.

### Step 5 — Code Generation + Security Loop (iterates up to 3 times)

This step alternates between two experts:

**Round per iteration:**
1. The **Principal Engineer** (Active or Re-engaged) generates complete source code using the TDD and UI plan. Code appears in the Code tab with syntax highlighting.
2. The **Security Engineer** (Active or Re-engaged) reviews the code for OWASP Top 10 vulnerabilities, injection issues, buffer overflows, and authentication weaknesses.
   - If the report starts with `PASSED` — the loop exits. Both experts are Released.
   - If findings are reported — the Engineer is Re-engaged for a new iteration incorporating the fixes.

After 3 iterations without a PASSED result, the loop exits and the Security tab shows the outstanding findings for manual remediation.

### Step 6 — User Guide (Technical Writer re-engaged)

The Technical Writer is brought back to produce a complete end-user guide for the generated application. They are Released again when done.

---

## 10. Expert Lifecycle

Each expert moves through states in sequence. You can watch these transitions live in the Team tab.

```
Standby  →  Active  →  Released
                ↑           ↓
            Re-engaged  ←───┘  (when called back for a later phase)
```

| State | Meaning | Tab highlight |
|---|---|---|
| Standby | Assembled, waiting for their phase | Normal |
| Active | Currently contributing to the workflow | Green / bold |
| Released | Phase complete, services no longer needed | Gray |
| Re-engaged | Called back for a subsequent phase | Blue / bold |

**Which expert is active at each step:**

| Step | Expert |
|---|---|
| 2 — UI Design | UX/UI Architect |
| 3 — Roadmap | Technical Project Manager |
| 4 — Documents | Technical Writer |
| 5a — Code Generation | Principal Engineer |
| 5b — Security Review | Security Engineer |
| 5 (loop) — Fix iteration | Principal Engineer (Re-engaged) |
| 6 — User Guide | Technical Writer (Re-engaged) |

---

## 11. Saving Your Work

### Save Code

Click **Save Code** after a workflow completes. A Save File dialog appears, pre-filled with:
- **File name:** your Project Name (or `GeneratedCode` if none was entered)
- **File type:** the correct extension for your selected language

The file is saved as UTF-8 text.

### Scaffold Project

Click **Scaffold Project** to create a complete directory structure. A folder browser appears — select the **parent** folder. The scaffold creates a subdirectory named after your Project Name.

See [Section 12](#12-scaffold-project-and-ai-config-files) for the full directory layout.

---

## 12. Scaffold Project and AI Config Files

Scaffold creates the following structure (example: Project Name = `InvoiceProcessor`):

```
InvoiceProcessor/
│
├── README.md                    ← Executive Summary
├── CLAUDE.md                    ← Claude Code instructions (auto-loaded)
├── AI_TEAM_SETUP.md             ← Universal AI system prompt (paste into any chat)
├── ai-team-context.json         ← Machine-readable team context
├── .gitignore                   ← Language-appropriate ignore rules
│
├── .github/
│   └── copilot-instructions.md  ← GitHub Copilot workspace instructions
│
├── src/
│   ├── Main.cs                  ← Generated source code
│   └── InvoiceProcessor.csproj  ← Project file (C# only)
│
└── docs/
    ├── TDD.md                   ← Technical Design Document
    ├── Roadmap.md               ← Phased development roadmap
    ├── UserGuide.md             ← End-user guide
    └── SecurityReport.md        ← Security audit findings
```

> Documents are only written if content was generated. If a workflow step was cancelled early, the corresponding file will be absent.

---

## 13. Using AI Config Files in Other Tools

The scaffold generates four files that make your professional team context permanent and portable.

### CLAUDE.md — Claude Code

Claude Code automatically reads `CLAUDE.md` from the project root the moment you open the project in any Claude Code session. No action required — the full team context (roles, constraints, architecture decisions) is injected automatically.

**What it provides:**
- Team roster with roles and behavioral constraints
- Project brief (name, goal, language, type)
- Executive summary
- Instructions for Claude to apply expert constraints to all code changes

### .github/copilot-instructions.md — GitHub Copilot and VS Enterprise

GitHub Copilot reads `.github/copilot-instructions.md` as workspace-level instructions for every suggestion it makes in that repository. In Visual Studio with Copilot enabled, this applies automatically.

**What it provides:**
- Project context and language standards
- Per-expert behavioral constraints for code generation
- Pointer to key documents (TDD, Roadmap, SecurityReport)

**To activate in Visual Studio:**
1. Ensure GitHub Copilot extension is installed and signed in
2. Open the project folder (the one containing `.github/`)
3. Copilot will pick up the instructions file automatically

### AI_TEAM_SETUP.md — Universal (ChatGPT, Gemini, Claude.ai, any chat AI)

This file contains a complete system prompt that establishes the professional team context in any AI chat interface.

**To use with ChatGPT:**
1. Open `AI_TEAM_SETUP.md` in a text editor
2. Copy the entire content (excluding the HTML comment at the top)
3. In ChatGPT, go to **Settings → Personalization → Custom Instructions** and paste it — OR paste it as the first message in a new conversation
4. The AI will respond as the named team with correct role identification

**To use with Google Gemini:**
1. Copy the content of `AI_TEAM_SETUP.md`
2. Paste it as a **System Instructions** block (Gemini Advanced) or as the first message
3. The team context is immediately active

**To use with Claude.ai (browser):**
1. Create a new Project at claude.ai/projects
2. Paste the `AI_TEAM_SETUP.md` content into the **Project Instructions** field
3. Every conversation in that project inherits the team context

**What it provides:**
- Project brief table
- Full expert roster with specialties and behavioral constraints
- Executive summary and TDD summary
- Interaction protocol (experts identify themselves by role in responses)

### ai-team-context.json — Machine-readable

A structured JSON file consumed by IDE extensions, build scripts, CI pipelines, or any custom tooling that needs to read project and team metadata programmatically.

```json
{
  "schema": "myagentbuilder/team-context/1.0",
  "project": { "name": "...", "goal": "...", "language": "...", "type": "..." },
  "team": [ { "role": "...", "specialty": "...", "constraint": "...", "status": "..." } ],
  "documents": { "technicalDesign": "docs/TDD.md", ... },
  "aiConfigs": { "claudeCode": "CLAUDE.md", ... }
}
```

---

## 14. Tips for Better Results

### Writing a strong Project Goal

The Project Goal is the single most important input. It drives every AI call in the workflow. Follow these principles:

- **Name the users.** "Warehouse staff" is better than "users."
- **Name the data.** "X12 850 purchase orders" is better than "orders."
- **Name the integrations.** "Reads from a SQL Server database" tells the engineer what to connect to.
- **Name the constraints.** "Must run offline" or "must support 10,000 records per minute" changes the architecture.
- **Name the outputs.** "Exports to PDF and sends via SMTP" prevents the engineer from inventing exports you don't need.

### Choosing optional experts wisely

More experts means more context injected into every prompt, which increases token usage and response time. Only check experts whose domain is genuinely in scope:

- Working with trading partners and interchange files → EDI + SEF
- Using the BOTS Python engine specifically → BOTS
- Formal QA process or handoff to a test team → QA Analyst
- Deploying to a server or container → DevOps
- Persistent data storage is a significant part of the design → Database Architect

### Reviewing before scaffolding

Before clicking Scaffold Project, review at minimum:
1. **Security tab** — if findings are listed (not PASSED), decide whether to address them manually or re-run
2. **Design Doc tab** — verify the architecture aligns with your intent
3. **Roadmap tab** — confirm phases match your actual project plan

### Re-running the workflow

Each Launch clears all output tabs and the Team roster and starts fresh. You can adjust the goal and re-run as many times as needed. Only the last run's state is retained.

---

## 15. Keyboard Shortcuts

| Shortcut | Action |
|---|---|
| `Alt+L` | Launch workflow |
| `Alt+C` | Cancel running workflow |

Standard Windows controls apply throughout: `Tab` to move between fields, `Space` to toggle checkboxes, arrow keys to select dropdown items.

---

## 16. Troubleshooting

### "Please enter your Anthropic API key before launching."

The API Key field is empty or contains only whitespace. Paste your `sk-ant-...` key from console.anthropic.com.

### API error 401 in the Console tab

Your API key is invalid or has been revoked. Generate a new key at console.anthropic.com → API Keys.

### API error 429 in the Console tab

You have hit your Anthropic rate limit. Wait a minute and re-launch, or check your usage limits at console.anthropic.com → Usage.

### API error 500 or connection timeout

Anthropic API is temporarily unavailable, or your network is blocking outbound HTTPS to `api.anthropic.com`. Retry after a few minutes. If behind a corporate proxy, configure the proxy in Windows network settings.

### Workflow completes but tabs are empty

This can happen if the API key was valid but responses contained error messages rather than content. Check the Console tab for `[ERROR]` lines showing what each agent returned.

### Scaffold Project creates empty doc files

A workflow step was cancelled or the AI returned an empty response for that step. Re-run the full workflow without cancelling, then scaffold again.

### The Scaffold Project button is not visible

The left panel is inside a ScrollViewer. If your window is short, scroll down in the left panel — the button row (Save Code / Scaffold Project) is below the progress bar, below the Launch/Cancel buttons. Resize the window taller to see all controls without scrolling.

### Pre-filling the key from an environment variable

To avoid pasting your API key each session, set it as a Windows user environment variable:

```powershell
[System.Environment]::SetEnvironmentVariable("ANTHROPIC_API_KEY", "sk-ant-YOUR-KEY", "User")
```

Then restart Visual Studio. The app can be updated to read this automatically on startup — ask your developer to add the following line to `MainWindow()`:

```csharp
PbApiKey.Password = Environment.GetEnvironmentVariable("ANTHROPIC_API_KEY") ?? string.Empty;
```

### Build error: "The type or namespace name 'AgentFramework' could not be found"

Ensure the file `Microsoft\AgentFramework\AgentClient.cs` is present in the project directory and included in the `.csproj`. It is not a NuGet package — it is a local source file.

### Generated code contains placeholder comments or TODO stubs

The code engineer prompt explicitly instructs the AI to produce complete code. If stubs appear, the goal description may be too vague for the AI to know what to generate. Add more specifics to the Project Goal and re-run.

---

*MyAgentBuilder — AI Development Team*  
*User Guide generated: 2026-06-16*
