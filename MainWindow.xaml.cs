using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Text.RegularExpressions;
using System.Windows.Documents;
using Microsoft.AgentFramework;

// Alias away the WinForms/WPF collision
using WpfBox     = System.Windows.MessageBox;
using WpfBrushes = System.Windows.Media.Brushes;

namespace MyAgentBuilder
{
    public partial class MainWindow : Window
    {
        private CancellationTokenSource? _cts;
        private readonly Utilities.Logger _logger = new();
        private SdlcProjectState? _currentState;

        // Live-bound team roster for the Team tab DataGrid
        public ObservableCollection<ExpertProfile> TeamRoster { get; } = new();

        // ── System Prompts ────────────────────────────────────────────────────
        private static class SP
        {
            public const string UiArchitect =
                "You are a senior UX/UI architect with expertise in professional enterprise application design. " +
                "Produce a structured UI specification with these sections: 1) Overview, 2) Component Hierarchy, " +
                "3) Navigation & Workflow, 4) Key Screens/Views, 5) Input Management, " +
                "6) Error & Validation Handling, 7) Accessibility. " +
                "Be specific and actionable — name exact controls, layout regions, and interaction patterns.";

            public const string ProjectManager =
                "You are a technical project manager with deep agile SDLC experience. " +
                "Produce a phased milestone roadmap in Markdown. For each phase include: " +
                "Phase objective, Key deliverables, Task breakdown, Dependencies, Security checkpoint, " +
                "Definition of Done. Assign each deliverable to the responsible expert role.";

            public const string TechWriter =
                "You are a senior technical writer specializing in enterprise software documentation. " +
                "Write with precision using Markdown with headers, bullet points, tables, and code blocks. " +
                "Adjust technical depth to the document's target audience.";

            public const string CodeEngineer =
                "You are a principal software engineer and technical lead. Write production-quality, compilable code with: " +
                "complete error handling, inline documentation for all public APIs, proper naming conventions, " +
                "security best practices, and build/run instructions. " +
                "Code must be complete and functional — no placeholders or TODO stubs.";

            public const string SecurityEngineer =
                "You are a senior application security engineer and penetration tester. " +
                "Analyze code for OWASP Top 10 vulnerabilities, injection attacks, buffer overflows, " +
                "improper input validation, insecure dependencies, and auth weaknesses. " +
                "For each finding report: vulnerability name, severity (Critical/High/Medium/Low), " +
                "affected location, exploit scenario, and remediation. " +
                "If no significant vulnerabilities exist, respond with exactly 'PASSED' on the first line " +
                "followed by a brief security attestation.";
        }

        private async void BtnRunSkill_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (_currentState == null)
                {
                    System.Windows.MessageBox.Show("Run the workflow first to set language/project type before running the skill.", "Run Skill", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                await Tools.CppExpertSkill.CppExpertSkillRunner.Execute(_currentState.DevelopmentLanguage, _currentState.ProjectType);
            }
            catch (Exception ex)
            {
                _logger.Log($"RunSkill failed: {ex}");
                System.Windows.MessageBox.Show($"RunSkill failed: {ex.Message}", "Run Skill", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        public MainWindow()
        {
            InitializeComponent();
        }

        // ── API key helpers ───────────────────────────────────────────────────

        private string GetApiKey() =>
            TxtApiKeyVisible.Visibility == Visibility.Visible
                ? TxtApiKeyVisible.Text
                : PbApiKey.Password;

        private void TglShowKey_Checked(object sender, RoutedEventArgs e)
        {
            TxtApiKeyVisible.Text = PbApiKey.Password;
            PbApiKey.Visibility = Visibility.Collapsed;
            TxtApiKeyVisible.Visibility = Visibility.Visible;
        }

        private void TglShowKey_Unchecked(object sender, RoutedEventArgs e)
        {
            PbApiKey.Password = TxtApiKeyVisible.Text;
            TxtApiKeyVisible.Visibility = Visibility.Collapsed;
            PbApiKey.Visibility = Visibility.Visible;
        }

        // ── Launch ────────────────────────────────────────────────────────────

        private async void BtnLaunch_Click(object sender, RoutedEventArgs e)
        {
            if (_cts != null) return;

            var apiKey = GetApiKey();
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                WpfBox.Show("Please enter your Anthropic API key before launching.",
                    "API Key Required", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            AgentClient.ApiKey = apiKey;
            _cts = new CancellationTokenSource();

            BtnLaunch.IsEnabled = false;
            BtnCancel.IsEnabled = true;
            TxtConsoleLog.Clear();
            ClearOutputTabs();
            TeamRoster.Clear();
            PbProgress.Value = 0;
            TxtStatus.Text = "Running...";
            LogToTerminal("[SYSTEM]: Launch initiated.");

            _currentState = new SdlcProjectState
            {
                ProjectRequirement = TxtGoal.Text,
                ProjectName        = TxtProjectName.Text.Trim(),
                GeneratedAt        = DateTime.Now
            };
            var state = _currentState;

            try
            {
                Dispatcher.Invoke(() =>
                {
                    state.DevelopmentLanguage = ((CmbLanguage.SelectedItem  as ComboBoxItem)?.Content?.ToString() ?? "C#").Trim();
                    state.ProjectType         = ((CmbProjectType.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Console EXE").Trim();
                });
            }
            catch { state.DevelopmentLanguage = "C#"; state.ProjectType = "Console EXE"; }

            LogToTerminal($"[SYSTEM]: Language={state.DevelopmentLanguage}  Type={state.ProjectType}");

            var progress = new Progress<(double v, string m)>(t =>
            {
                try { PbProgress.Value = t.v; } catch { }
                try { if (!string.IsNullOrEmpty(t.m)) TxtStatus.Text = t.m; } catch { }
            });

            void Report(double p, string msg = null)
            {
                ((IProgress<(double, string)>)progress).Report((p, msg));
                _logger.Log($"Progress {p:F0}%: {msg}");
            }

            try
            {
                var ct = _cts.Token;
                await Task.Run(async () =>
                {
                    Report(5, "Starting workflow...");

                    StepAssembleExperts(state, Report);                  if (ct.IsCancellationRequested) return;
                    await StepUiDesign(state, Report, ct);               if (ct.IsCancellationRequested) return;
                    await StepRoadmap(state, Report, ct);                if (ct.IsCancellationRequested) return;
                    await StepDesignDocs(state, Report, ct);             if (ct.IsCancellationRequested) return;
                    await StepCodeAndSecurity(state, Report, ct);        if (ct.IsCancellationRequested) return;
                    await StepUserGuide(state, Report, ct);

                    Report(100, "Completed");
                    UpdateLog("--- Workflow completed successfully ---");
                    Dispatcher.Invoke(() => PopulateOutputTabs(state));
                }, ct);
            }
            catch (OperationCanceledException)
            {
                LogToTerminal("[SYSTEM]: Workflow cancelled.");
            }
            catch (Exception ex)
            {
                _logger.Log($"Workflow error: {ex}");
                WpfBox.Show($"Workflow failure: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                BtnLaunch.IsEnabled = true;
                BtnCancel.IsEnabled = false;
                _cts?.Dispose();
                _cts = null;
                Dispatcher.Invoke(() => { TxtStatus.Text = "Idle"; PbProgress.Value = 0; });
                LogToTerminal("[SYSTEM]: Run finished.");
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            if (_cts == null || _cts.IsCancellationRequested) return;
            _cts.Cancel();
            TxtStatus.Text = "Cancelling...";
            LogToTerminal("[SYSTEM]: Cancellation requested.");
        }

        // ── Workflow Steps ────────────────────────────────────────────────────

        private void StepAssembleExperts(SdlcProjectState state, Action<double, string> report)
        {
            UpdateLog("Step 1: Assembling expert panel...");

            var lang = state.DevelopmentLanguage ?? "C#";
            var type = state.ProjectType ?? "Console EXE";

            void Add(ExpertProfile ep)
            {
                state.ActiveExperts.Add(ep);
                Dispatcher.Invoke(() => TeamRoster.Add(ep));
                LogToTerminal($"  [Standby] {ep.Role}");
            }

            Add(new ExpertProfile
            {
                Role                = $"Principal {lang} Engineer",
                Specialty           = BuildEngineerSpecialty(lang, type),
                BehavioralConstraint= BuildEngineerConstraint(lang)
            });
            Add(new ExpertProfile
            {
                Role                = "Senior UX/UI Architect",
                Specialty           = type.Contains("Windows") ? "Desktop-first UX, visual hierarchy, accessibility for Windows desktop."
                                    : type.Contains("Web")     ? "Web UX, responsive design, single-page application patterns."
                                    : "CLI and lightweight UX for command-line tools.",
                BehavioralConstraint= "Clarity-first design, keyboard navigation, WCAG accessibility, minimal modal dialogs."
            });
            Add(new ExpertProfile
            {
                Role                = "Application Security Engineer",
                Specialty           = type.Contains("DLL") ? "API fuzzing, ABI regression, interface boundary verification."
                                    : "Penetration testing, input validation, injection prevention, authentication.",
                BehavioralConstraint= "Report all findings with OWASP category, severity, exploit vector, and remediation."
            });
            Add(new ExpertProfile
            {
                Role                = "Technical Project Manager",
                Specialty           = "Agile SDLC, milestone planning, risk management, and delivery tracking.",
                BehavioralConstraint= "Phased roadmaps with clear deliverables, dependencies, and Definition of Done."
            });
            Add(new ExpertProfile
            {
                Role                = "Senior Technical Writer",
                Specialty           = "Executive summaries, TDDs, API references, and end-user guides.",
                BehavioralConstraint= "Precise Markdown, appropriate technical depth per document type."
            });

            // Optional domain experts
            Dispatcher.Invoke(() =>
            {
                if (ChkEdi.IsChecked      == true) Add(new ExpertProfile { Role = "EDI Standards Expert",    Specialty = "ANSI X12, EDIFACT compliance, interchange control, trading partner setup." });
                if (ChkSef.IsChecked      == true) Add(new ExpertProfile { Role = "SEF Data Specialist",     Specialty = "Standard Exchange Format structural template mapping and validation." });
                if (ChkBots.IsChecked     == true) Add(new ExpertProfile { Role = "BOTS EDI Mapping Expert", Specialty = "Python BOTS configuration, engine mapping tables, translation rules." });
                if (ChkQa.IsChecked       == true) Add(new ExpertProfile { Role = "QA Analyst",              Specialty = "Test strategy, test case design, defect tracking, acceptance criteria." });
                if (ChkDevOps.IsChecked   == true) Add(new ExpertProfile { Role = "DevOps / CI-CD Engineer", Specialty = "Build pipelines, containerization, deployment automation, observability." });
                if (ChkDatabase.IsChecked == true) Add(new ExpertProfile { Role = "Database Architect",      Specialty = "Schema design, indexing, query optimization, data migration." });
            });

            var manifest = new StringBuilder("# Active Expert Panel\n\n");
            foreach (var ep in state.ActiveExperts)
            {
                manifest.AppendLine($"- **{ep.Role}**: {ep.Specialty}");
                if (!string.IsNullOrEmpty(ep.BehavioralConstraint))
                    manifest.AppendLine($"  *Constraint:* {ep.BehavioralConstraint}");
            }
            state.AssembledExpertManifest = manifest.ToString();
            report(12, "Expert panel assembled");
        }

        private async Task StepUiDesign(SdlcProjectState state, Action<double, string> report, CancellationToken ct)
        {
            UpdateLog("Step 2: UI/UX architecture planning...");
            SetExpertStatus(state, "UX/UI Architect", ExpertStatus.Active);

            var prompt =
                $"Project: {state.ProjectName}\nGoal: {state.ProjectRequirement}\n" +
                $"Language: {state.DevelopmentLanguage} | Type: {state.ProjectType}\n\n" +
                $"Expert panel:\n{state.AssembledExpertManifest}\n\n" +
                "Design the complete UI architecture. Include component hierarchy, navigation flows, " +
                "key screens with their controls, input validation zones, and error states.";

            state.UiPlan = await RunAgentPrompt("UiArchitect", prompt, SP.UiArchitect, ct);
            LogToTerminal($"\n[UI ARCHITECTURE COMPLETE]\n{Excerpt(state.UiPlan)}\n");

            SetExpertStatus(state, "UX/UI Architect", ExpertStatus.Released);
            report(28, "UI architecture complete");
        }

        private async Task StepRoadmap(SdlcProjectState state, Action<double, string> report, CancellationToken ct)
        {
            UpdateLog("Step 3: Generating phased development roadmap...");
            SetExpertStatus(state, "Project Manager", ExpertStatus.Active);

            var prompt =
                $"Project: {state.ProjectName}\nGoal: {state.ProjectRequirement}\n" +
                $"Language: {state.DevelopmentLanguage} | Type: {state.ProjectType}\n\n" +
                $"Expert panel:\n{state.AssembledExpertManifest}\n\n" +
                $"UI architecture:\n{state.UiPlan}\n\n" +
                "Create a comprehensive phased roadmap. Mark each phase with which expert is active. " +
                "Explicitly call out security review checkpoints.";

            state.PhasedRoadmap = await RunAgentPrompt("ProjectManager", prompt, SP.ProjectManager, ct);
            LogToTerminal($"\n[ROADMAP STAGED]\n{Excerpt(state.PhasedRoadmap)}\n");

            SetExpertStatus(state, "Project Manager", ExpertStatus.Released);
            report(42, "Roadmap compiled");
        }

        private async Task StepDesignDocs(SdlcProjectState state, Action<double, string> report, CancellationToken ct)
        {
            UpdateLog("Step 4: Generating Executive Summary and TDD...");
            SetExpertStatus(state, "Technical Writer", ExpertStatus.Active);

            state.ExecutiveSummary = await RunAgentPrompt("TechWriter",
                $"Write an executive summary for:\nProject: {state.ProjectName}\nGoal: {state.ProjectRequirement}\n" +
                $"Language: {state.DevelopmentLanguage} | Type: {state.ProjectType}\n\n" +
                "Cover: business objective, target users, key capabilities, technology stack, success criteria.",
                SP.TechWriter, ct);

            report(50, "Executive summary done");
            if (ct.IsCancellationRequested) return;

            state.TechnicalDesignDoc = await RunAgentPrompt("TechWriter",
                $"Project: {state.ProjectName}\n\nExpert panel:\n{state.AssembledExpertManifest}\n\n" +
                $"Roadmap:\n{state.PhasedRoadmap}\n\nUI architecture:\n{state.UiPlan}\n\n" +
                "Write a formal TDD covering: system architecture, component design, data models, " +
                "API contracts, error handling, security controls, testing approach, deployment.",
                SP.TechWriter, ct);

            LogToTerminal("[DESIGN DOCS GENERATED]");
            SetExpertStatus(state, "Technical Writer", ExpertStatus.Released);
            report(58, "Design documents generated");
        }

        private async Task StepCodeAndSecurity(SdlcProjectState state, Action<double, string> report, CancellationToken ct)
        {
            UpdateLog("Step 5: Code generation + security review loop (max 3 iterations)...");

            var lang = state.DevelopmentLanguage ?? "C#";
            bool passed = false;
            int iteration = 0;

            while (!passed && iteration < 3 && !ct.IsCancellationRequested)
            {
                iteration++;

                // ── Code generation ───────────────────────────────────────
                SetExpertStatus(state, lang + " Engineer",
                    iteration == 1 ? ExpertStatus.Active : ExpertStatus.ReEngaged);

                var codePrompt =
                    $"Project: {state.ProjectName}\nLanguage: {lang} | Type: {state.ProjectType}\n\n" +
                    $"TDD:\n{state.TechnicalDesignDoc}\n\nUI architecture:\n{state.UiPlan}\n\n" +
                    (iteration > 1 ? $"Security findings to fix:\n{state.SecurityTestReport}\n\n" : "") +
                    $"Generate complete, production-ready {lang} source code implementing the above design.";

                state.GeneratedCode = await RunAgentPrompt("CodeEngineer", codePrompt, SP.CodeEngineer, ct);
                report(62 + iteration * 4, $"Code generation iteration {iteration} done");

                SetExpertStatus(state, lang + " Engineer", ExpertStatus.Released);

                try { Dispatcher.Invoke(() => UpdateCodePreview(state.GeneratedCode ?? string.Empty, lang)); } catch { }
                if (ct.IsCancellationRequested) break;

                // ── Security review ───────────────────────────────────────
                SetExpertStatus(state, "Security Engineer",
                    iteration == 1 ? ExpertStatus.Active : ExpertStatus.ReEngaged);

                state.SecurityTestReport = await RunAgentPrompt("SecurityEngineer",
                    $"Language: {lang}\n\nCode to review:\n{state.GeneratedCode}",
                    SP.SecurityEngineer, ct);

                report(70 + iteration * 4, $"Security review iteration {iteration} done");

                if (state.SecurityTestReport.TrimStart().StartsWith("PASSED", StringComparison.OrdinalIgnoreCase))
                {
                    passed = true;
                    SetExpertStatus(state, "Security Engineer", ExpertStatus.Released);
                    UpdateLog($"  [PASS] Security review cleared on iteration {iteration}.");
                }
                else
                {
                    // Keep security engineer visible as "Released" until next round
                    SetExpertStatus(state, "Security Engineer", ExpertStatus.Released);
                    UpdateLog($"  [WARN] Iteration {iteration}: findings flagged — looping back to engineer.");
                }
            }

            if (!passed)
                UpdateLog("  [INFO] Max iterations reached. Review the Security tab for outstanding findings.");
        }

        private async Task StepUserGuide(SdlcProjectState state, Action<double, string> report, CancellationToken ct)
        {
            UpdateLog("Step 6: Compiling user guide...");
            SetExpertStatus(state, "Technical Writer", ExpertStatus.ReEngaged);

            state.UserGuide = await RunAgentPrompt("TechWriter",
                $"Project: {state.ProjectName} | Type: {state.ProjectType}\n\n" +
                $"TDD:\n{state.TechnicalDesignDoc}\n\n" +
                $"Code excerpt:\n{Excerpt(state.GeneratedCode, 3000)}\n\n" +
                "Write a complete end-user guide covering: installation/setup, first-run configuration, " +
                "core features with step-by-step instructions, error messages and resolutions, " +
                "keyboard shortcuts, and a troubleshooting FAQ.",
                SP.TechWriter, ct);

            SetExpertStatus(state, "Technical Writer", ExpertStatus.Released);
            LogToTerminal("[USER GUIDE COMPILED]");
            report(94, "User guide compiled");
        }

        // ── Expert Lifecycle Helpers ──────────────────────────────────────────

        private void SetExpertStatus(SdlcProjectState state, string roleFragment, ExpertStatus status)
        {
            var ep = state.ActiveExperts.Find(x =>
                x.Role.Contains(roleFragment, StringComparison.OrdinalIgnoreCase));
            if (ep == null) return;
            Dispatcher.Invoke(() => ep.Status = status);
            LogToTerminal($"  [{ep.StatusDisplay}] {ep.Role}");
        }

        // ── UI Helpers ────────────────────────────────────────────────────────

        private void PopulateOutputTabs(SdlcProjectState state)
        {
            TxtExecSummary.Text    = state.ExecutiveSummary    ?? string.Empty;
            TxtRoadmap.Text        = state.PhasedRoadmap       ?? string.Empty;
            TxtDesignDoc.Text      = state.TechnicalDesignDoc  ?? string.Empty;
            TxtSecurityReport.Text = state.SecurityTestReport  ?? string.Empty;
            TxtUserGuide.Text      = state.UserGuide           ?? string.Empty;
        }

        private void ClearOutputTabs()
        {
            TxtExecSummary.Text = TxtRoadmap.Text = TxtDesignDoc.Text =
            TxtSecurityReport.Text = TxtUserGuide.Text = string.Empty;
            TxtCodePreview.Document.Blocks.Clear();
        }

        private void LogToTerminal(string msg) => Dispatcher.Invoke(() =>
        {
            TxtConsoleLog.AppendText($"{msg}\r\n");
            TxtConsoleLog.ScrollToEnd();
        });

        private void UpdateLog(string msg) => LogToTerminal($"\r\n[SYSTEM]: {msg}");

        private static string Excerpt(string text, int maxChars = 500)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            return text.Length <= maxChars ? text : text[..maxChars] + "…";
        }

        // ── Agent Client Wrapper ──────────────────────────────────────────────

        private async Task<string> RunAgentPrompt(
            string agentType, string content, string systemPrompt = null,
            CancellationToken ct = default)
        {
            try
            {
                var result = await AgentClient.SendPromptAsync(agentType, content, systemPrompt, ct);
                _logger.Log($"Agent[{agentType}] -> {Excerpt(result)}");
                return result ?? string.Empty;
            }
            catch (OperationCanceledException) { LogToTerminal($"[INFO] {agentType} cancelled."); return string.Empty; }
            catch (Exception ex)               { LogToTerminal($"[ERROR] {agentType}: {ex.Message}"); _logger.Log($"Agent[{agentType}] error: {ex}"); return string.Empty; }
        }

        // ── Save Code ─────────────────────────────────────────────────────────

        private void BtnSaveCode_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var code = _currentState?.GeneratedCode;
                if (string.IsNullOrEmpty(code))
                {
                    WpfBox.Show("No generated code to save. Run the workflow first.",
                        "Save Code", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
                var ext = ExtensionForLanguage(_currentState?.DevelopmentLanguage ?? "C#");
                var dlg = new Microsoft.Win32.SaveFileDialog
                {
                    FileName   = SanitizeFileName(!string.IsNullOrWhiteSpace(_currentState?.ProjectName) ? _currentState.ProjectName : "GeneratedCode"),
                    DefaultExt = ext,
                    Filter     = $"Code (*{ext})|*{ext}|All files (*.*)|*.*"
                };
                if (dlg.ShowDialog() == true)
                {
                    File.WriteAllText(dlg.FileName, code, Encoding.UTF8);
                    _logger.Log($"Saved code to {dlg.FileName}");
                    WpfBox.Show($"Saved to {dlg.FileName}", "Saved", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                _logger.Log($"Save code failed: {ex}");
                WpfBox.Show($"Save failed: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ── Scaffold Project ──────────────────────────────────────────────────

        private void BtnScaffold_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var state = _currentState;
                if (state == null)
                {
                    WpfBox.Show("Run the workflow first to generate project artifacts.",
                        "Scaffold Project", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                using var dlg = new System.Windows.Forms.FolderBrowserDialog
                    { Description = "Select the parent folder for the new project scaffold" };
                if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;

                var projectName = SanitizeFileName(
                    !string.IsNullOrWhiteSpace(state.ProjectName) ? state.ProjectName : "GeneratedProject");
                var projectDir = Path.Combine(dlg.SelectedPath, projectName);
                var srcDir     = Path.Combine(projectDir, "src");
                var docsDir    = Path.Combine(projectDir, "docs");
                var aiDir      = Path.Combine(projectDir, ".github");

                Directory.CreateDirectory(srcDir);
                Directory.CreateDirectory(docsDir);
                Directory.CreateDirectory(aiDir);

                // ── Source code ───────────────────────────────────────────
                var ext = ExtensionForLanguage(state.DevelopmentLanguage ?? "C#");
                File.WriteAllText(Path.Combine(srcDir, "Main" + ext), state.GeneratedCode ?? string.Empty, Encoding.UTF8);

                var lang = (state.DevelopmentLanguage ?? "C#").ToLowerInvariant();
                if (lang is "c#" or "csharp")
                {
                    var outputType = state.ProjectType?.Contains("DLL")     == true ? "Library"
                                   : state.ProjectType?.Contains("Windows") == true ? "WinExe" : "Exe";
                    var useWpf = state.ProjectType?.Contains("Windows") == true ? "\n    <UseWPF>true</UseWPF>" : "";
                    File.WriteAllText(Path.Combine(srcDir, projectName + ".csproj"),
                        $"<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n" +
                        $"    <OutputType>{outputType}</OutputType>\n" +
                        $"    <TargetFramework>net8.0{(outputType == "Library" ? "" : "-windows")}</TargetFramework>\n" +
                        $"    <Nullable>enable</Nullable>\n    <ImplicitUsings>enable</ImplicitUsings>{useWpf}\n" +
                        $"  </PropertyGroup>\n</Project>\n", Encoding.UTF8);
                }

                // ── Documentation ─────────────────────────────────────────
                File.WriteAllText(Path.Combine(projectDir, "README.md"),
                    $"# {projectName}\n\n{state.ExecutiveSummary ?? state.ProjectRequirement}", Encoding.UTF8);
                WriteDocIfNotEmpty(docsDir, "TDD.md",            state.TechnicalDesignDoc);
                WriteDocIfNotEmpty(docsDir, "Roadmap.md",        state.PhasedRoadmap);
                WriteDocIfNotEmpty(docsDir, "UserGuide.md",      state.UserGuide);
                WriteDocIfNotEmpty(docsDir, "SecurityReport.md", state.SecurityTestReport);

                // ── .gitignore ────────────────────────────────────────────
                File.WriteAllText(Path.Combine(projectDir, ".gitignore"),
                    GenerateGitIgnore(state.DevelopmentLanguage ?? "C#"), Encoding.UTF8);

                // ── AI team context files ─────────────────────────────────
                AiConfigGenerator.WriteAll(projectDir, aiDir, state);

                _logger.Log($"Scaffold created at {projectDir}");
                WpfBox.Show(
                    $"Scaffold created at:\n{projectDir}\n\n" +
                    "AI config files generated:\n" +
                    "  • CLAUDE.md — Claude Code (auto-loaded)\n" +
                    "  • .github/copilot-instructions.md — GitHub Copilot / VS Enterprise\n" +
                    "  • AI_TEAM_SETUP.md — universal (ChatGPT, Gemini, any chat AI)\n" +
                    "  • ai-team-context.json — machine-readable context",
                    "Scaffold Created", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                _logger.Log($"Scaffold failed: {ex}");
                WpfBox.Show($"Scaffold failed: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static void WriteDocIfNotEmpty(string dir, string filename, string content)
        {
            if (!string.IsNullOrWhiteSpace(content))
                File.WriteAllText(Path.Combine(dir, filename), content, Encoding.UTF8);
        }

        // ── Code Preview (syntax-highlighted) ────────────────────────────────

        private void UpdateCodePreview(string code, string language)
        {
            try
            {
                TxtCodePreview.Document.Blocks.Clear();
                var para = new Paragraph();
                var keywords = GetKeywordsForLanguage(language);
                var wordRx   = new Regex(@"(\w+)|([^\w\r\n]+)");

                string commentMark = language.Equals("Python",     StringComparison.OrdinalIgnoreCase) ||
                                     language.Equals("PowerShell", StringComparison.OrdinalIgnoreCase)
                                     ? "#" : "//";

                foreach (var line in code.Replace("\r\n", "\n").Split('\n'))
                {
                    int ci = line.IndexOf(commentMark, StringComparison.Ordinal);
                    string codePart    = ci >= 0 ? line[..ci]  : line;
                    string commentPart = ci >= 0 ? line[ci..]  : null;

                    foreach (Match m in wordRx.Matches(codePart))
                    {
                        var run = new Run(m.Value);
                        if (keywords.Contains(m.Value))
                        {
                            run.Foreground = WpfBrushes.Blue;
                            run.FontWeight = System.Windows.FontWeights.SemiBold;
                        }
                        para.Inlines.Add(run);
                    }

                    if (commentPart != null)
                        para.Inlines.Add(new Run(commentPart + "\n") { Foreground = WpfBrushes.Green });
                    else
                        para.Inlines.Add(new Run("\n"));
                }
                TxtCodePreview.Document.Blocks.Add(para);
            }
            catch (Exception ex) { _logger.Log($"Code preview error: {ex}"); }
        }

        private static HashSet<string> GetKeywordsForLanguage(string language)
        {
            var s = new HashSet<string>(StringComparer.Ordinal);
            switch ((language ?? string.Empty).ToLowerInvariant())
            {
                case "c#": case "csharp":
                    s.UnionWith(new[] { "public","private","protected","internal","class","interface","void","int","string","bool","using","namespace","return","async","await","new","static","var","readonly","override","virtual","abstract","sealed","partial" }); break;
                case "c++": case "cpp": case "c":
                    s.UnionWith(new[] { "int","char","float","double","return","struct","class","if","else","for","while","namespace","new","delete","void","const","auto","template","include" }); break;
                case "python":
                    s.UnionWith(new[] { "def","class","import","from","return","if","elif","else","for","while","async","await","self","None","True","False","with","as","in","not","and","or","lambda","yield" }); break;
                case "powershell":
                    s.UnionWith(new[] { "function","param","if","else","foreach","return","switch","try","catch","finally","begin","process","end" }); break;
                case "javascript": case "typescript":
                    s.UnionWith(new[] { "function","const","let","var","return","if","else","class","import","export","async","await","new","this","typeof","interface","type","extends","implements" }); break;
                case "java":
                    s.UnionWith(new[] { "public","private","protected","class","void","int","new","return","import","package","static","final","interface","extends","implements","throws" }); break;
                case "go":
                    s.UnionWith(new[] { "func","package","import","var","const","return","struct","interface","go","chan","defer","if","else","for","range","map","make","nil" }); break;
                case "rust":
                    s.UnionWith(new[] { "fn","let","mut","struct","impl","return","pub","use","match","if","else","for","in","while","loop","mod","trait","enum","where","unsafe" }); break;
                default:
                    s.UnionWith(new[] { "return","if","else","for","while","class","function" }); break;
            }
            return s;
        }

        // ── Static Utilities ──────────────────────────────────────────────────

        private static string ExtensionForLanguage(string language) =>
            (language ?? string.Empty).ToLowerInvariant() switch
            {
                "c#" or "csharp"   => ".cs",
                "c++" or "cpp"     => ".cpp",
                "c"                => ".c",
                "python"           => ".py",
                "powershell"       => ".ps1",
                "javascript"       => ".js",
                "typescript"       => ".ts",
                "java"             => ".java",
                "go"               => ".go",
                "rust"             => ".rs",
                _                  => ".txt"
            };

        private static string SanitizeFileName(string name)
        {
            foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return name.Trim().Replace(' ', '_');
        }

        private static string BuildEngineerSpecialty(string lang, string type) =>
            type.Contains("Windows") && lang.Equals("C#", StringComparison.OrdinalIgnoreCase)
                ? "WPF/.NET desktop architecture, MVVM, high-performance UI threading, and packaging."
            : lang.Equals("C++", StringComparison.OrdinalIgnoreCase)
                ? "Native library design, ABI stability, RAII, memory management, and secure interop."
            : $"{lang} system design, performance optimization, and secure architecture.";

        private static string BuildEngineerConstraint(string lang) =>
            lang.Equals("C++", StringComparison.OrdinalIgnoreCase)
                ? "Meticulous about pointer ownership, RAII, and Doxygen-style comments for exported APIs."
                : "Meticulous about code quality, documentation, error handling, and reproducible build instructions.";

        private static string GenerateGitIgnore(string language) =>
            (language ?? string.Empty).ToLowerInvariant() switch
            {
                "c#" or "csharp"         => "bin/\nobj/\n*.user\n.vs/\n*.suo\npackages/\n*.nupkg\n",
                "python"                 => "__pycache__/\n*.py[cod]\n*.egg-info/\ndist/\nbuild/\n.env\nvenv/\n",
                "javascript" or "typescript" => "node_modules/\ndist/\n.env\n*.log\n",
                "java"                   => "*.class\n*.jar\ntarget/\n.idea/\n*.iml\n",
                "go"                     => "*.exe\n*.out\nvendor/\n",
                "rust"                   => "target/\nCargo.lock\n",
                _                        => "*.log\n*.tmp\n.DS_Store\n"
            };
    }

    // ═════════════════════════════════════════════════════════════════════════
    // AI Configuration File Generator
    // ═════════════════════════════════════════════════════════════════════════

    internal static class AiConfigGenerator
    {
        /// <summary>
        /// Writes all AI-platform configuration files into the scaffolded project.
        /// These files make the professional team context permanent and reloadable
        /// in any AI tool — Claude, GitHub Copilot, ChatGPT, Gemini, etc.
        /// </summary>
        internal static void WriteAll(string projectDir, string githubDir, SdlcProjectState s)
        {
            // Claude Code — auto-loaded from project root
            File.WriteAllText(Path.Combine(projectDir, "CLAUDE.md"),
                BuildClaudeMd(s), Encoding.UTF8);

            // GitHub Copilot / VS Enterprise — workspace instructions
            File.WriteAllText(Path.Combine(githubDir, "copilot-instructions.md"),
                BuildCopilotInstructions(s), Encoding.UTF8);

            // Universal paste-anywhere prompt (ChatGPT, Gemini, any chat AI)
            File.WriteAllText(Path.Combine(projectDir, "AI_TEAM_SETUP.md"),
                BuildUniversalSetup(s), Encoding.UTF8);

            // Machine-readable JSON context (IDE extensions, custom tooling)
            File.WriteAllText(Path.Combine(projectDir, "ai-team-context.json"),
                BuildJsonContext(s), Encoding.UTF8);
        }

        // ── CLAUDE.md ─────────────────────────────────────────────────────────
        // Claude Code reads this automatically from the project root.
        // It sets the context for every Claude Code session in this project.
        private static string BuildClaudeMd(SdlcProjectState s)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"# {s.ProjectName}");
            sb.AppendLine();
            sb.AppendLine("## Project");
            sb.AppendLine($"- **Goal:** {s.ProjectRequirement}");
            sb.AppendLine($"- **Language:** {s.DevelopmentLanguage}");
            sb.AppendLine($"- **Type:** {s.ProjectType}");
            sb.AppendLine($"- **Generated:** {s.GeneratedAt:yyyy-MM-dd}");
            sb.AppendLine();
            sb.AppendLine("## Development Team");
            sb.AppendLine("This project was bootstrapped with a professional AI development team.");
            sb.AppendLine("When working here, apply the behavioral constraints of each expert:");
            sb.AppendLine();
            foreach (var ep in s.ActiveExperts)
            {
                sb.AppendLine($"### {ep.Role}");
                sb.AppendLine($"> {ep.Specialty}");
                if (!string.IsNullOrEmpty(ep.BehavioralConstraint))
                    sb.AppendLine($"**Constraint:** {ep.BehavioralConstraint}");
                sb.AppendLine();
            }
            if (!string.IsNullOrEmpty(s.ExecutiveSummary))
            {
                sb.AppendLine("## Executive Summary");
                sb.AppendLine(s.ExecutiveSummary);
                sb.AppendLine();
            }
            sb.AppendLine("## Claude Code Instructions");
            sb.AppendLine($"- Primary language: **{s.DevelopmentLanguage}**");
            sb.AppendLine("- Apply the expert constraints above for all code changes.");
            sb.AppendLine("- Security reviews must align with the Application Security Engineer's findings in `docs/SecurityReport.md`.");
            sb.AppendLine("- Reference `docs/TDD.md` for architectural decisions before proposing changes.");
            sb.AppendLine("- Keep `docs/Roadmap.md` current when milestones are reached.");
            return sb.ToString();
        }

        // ── .github/copilot-instructions.md ──────────────────────────────────
        // GitHub Copilot (and VS Enterprise Copilot agent) reads this as
        // workspace-level instructions for every request in this repo.
        private static string BuildCopilotInstructions(SdlcProjectState s)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"# Copilot Instructions — {s.ProjectName}");
            sb.AppendLine();
            sb.AppendLine("## Project Context");
            sb.AppendLine($"**Goal:** {s.ProjectRequirement}");
            sb.AppendLine($"**Language:** {s.DevelopmentLanguage} | **Type:** {s.ProjectType}");
            sb.AppendLine();
            sb.AppendLine("## Team Constraints");
            sb.AppendLine("This workspace was designed by a professional AI development team. Apply these role constraints:");
            sb.AppendLine();
            foreach (var ep in s.ActiveExperts)
            {
                if (string.IsNullOrEmpty(ep.BehavioralConstraint)) continue;
                sb.AppendLine($"**{ep.Role}:** {ep.BehavioralConstraint}");
            }
            sb.AppendLine();
            sb.AppendLine("## Code Standards");
            sb.AppendLine($"- All new code must be written in **{s.DevelopmentLanguage}**.");
            sb.AppendLine("- Follow the architectural decisions in `docs/TDD.md`.");
            sb.AppendLine("- Every function must have documentation comments.");
            sb.AppendLine("- Security findings in `docs/SecurityReport.md` must be resolved before merge.");
            sb.AppendLine("- Test coverage is required for all public APIs.");
            sb.AppendLine();
            sb.AppendLine("## Key Documents");
            sb.AppendLine("- `docs/TDD.md` — Technical design decisions");
            sb.AppendLine("- `docs/Roadmap.md` — Phased milestone plan");
            sb.AppendLine("- `docs/SecurityReport.md` — Security findings");
            sb.AppendLine("- `docs/UserGuide.md` — End-user documentation");
            return sb.ToString();
        }

        // ── AI_TEAM_SETUP.md ──────────────────────────────────────────────────
        // Paste the contents of this file as a system prompt in ANY AI chat tool
        // (ChatGPT, Gemini, Claude.ai, etc.) to instantly load the team context.
        private static string BuildUniversalSetup(SdlcProjectState s)
        {
            var sb = new StringBuilder();
            sb.AppendLine("<!--");
            sb.AppendLine("  AI_TEAM_SETUP.md");
            sb.AppendLine("  Paste this file's content as a SYSTEM PROMPT in any AI tool:");
            sb.AppendLine("  ChatGPT | Google Gemini | Claude.ai | Copilot Chat | any LLM");
            sb.AppendLine("  It establishes the professional development team context instantly.");
            sb.AppendLine("-->");
            sb.AppendLine();
            sb.AppendLine("# Professional Development Team — System Context");
            sb.AppendLine();
            sb.AppendLine("You are operating as a coordinated professional software development team.");
            sb.AppendLine("Respond as the appropriate expert for each request, citing your role.");
            sb.AppendLine("When multiple experts are relevant, synthesize their perspectives.");
            sb.AppendLine();
            sb.AppendLine("---");
            sb.AppendLine();
            sb.AppendLine("## Project Brief");
            sb.AppendLine($"| Field | Value |");
            sb.AppendLine($"|-------|-------|");
            sb.AppendLine($"| Name | {s.ProjectName} |");
            sb.AppendLine($"| Goal | {s.ProjectRequirement} |");
            sb.AppendLine($"| Language | {s.DevelopmentLanguage} |");
            sb.AppendLine($"| Type | {s.ProjectType} |");
            sb.AppendLine($"| Generated | {s.GeneratedAt:yyyy-MM-dd} |");
            sb.AppendLine();
            sb.AppendLine("## Active Expert Roster");
            sb.AppendLine();
            int n = 1;
            foreach (var ep in s.ActiveExperts)
            {
                sb.AppendLine($"### {n++}. {ep.Role}");
                sb.AppendLine($"**Specialty:** {ep.Specialty}");
                if (!string.IsNullOrEmpty(ep.BehavioralConstraint))
                    sb.AppendLine($"**Behavioral Constraint:** {ep.BehavioralConstraint}");
                sb.AppendLine();
            }
            if (!string.IsNullOrEmpty(s.ExecutiveSummary))
            {
                sb.AppendLine("---");
                sb.AppendLine();
                sb.AppendLine("## Executive Summary");
                sb.AppendLine(s.ExecutiveSummary);
                sb.AppendLine();
            }
            if (!string.IsNullOrEmpty(s.TechnicalDesignDoc))
            {
                sb.AppendLine("---");
                sb.AppendLine();
                sb.AppendLine("## Technical Design (Summary)");
                // Include first 2000 chars of TDD so context doesn't overflow
                sb.AppendLine(s.TechnicalDesignDoc.Length > 2000
                    ? s.TechnicalDesignDoc[..2000] + "\n\n*(See docs/TDD.md for full document)*"
                    : s.TechnicalDesignDoc);
                sb.AppendLine();
            }
            sb.AppendLine("---");
            sb.AppendLine();
            sb.AppendLine("## Interaction Protocol");
            sb.AppendLine("1. Identify which expert's perspective is most relevant before responding.");
            sb.AppendLine("2. Preface responses with your role, e.g. **[Principal Engineer]:** or **[Security Engineer]:**");
            sb.AppendLine("3. If multiple experts are needed, present each perspective under its own role heading.");
            sb.AppendLine("4. Always respect each expert's behavioral constraint listed above.");
            sb.AppendLine("5. When generating code, apply the code engineer's constraint: production-quality, no stubs.");
            sb.AppendLine("6. When reviewing code, apply the security engineer's constraint: OWASP Top 10 coverage.");
            sb.AppendLine();
            sb.AppendLine($"*Generated by MyAgentBuilder on {s.GeneratedAt:yyyy-MM-dd HH:mm}*");
            return sb.ToString();
        }

        // ── .vsagentic ────────────────────────────────────────────────────────
        // Visual Studio 2026 AI agent skill definition.
        // Loaded automatically when the project is open in VS2026 with the
        // AI Agent extension enabled. Defines the team's system prompt and
        // four inline skills invocable from the Copilot agent sidebar.
        private static string BuildVsAgentic(SdlcProjectState s)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"# VS2026 AI Agent — {s.ProjectName}");
            sb.AppendLine($"# Generated by MyAgentBuilder on {s.GeneratedAt:yyyy-MM-dd}");
            sb.AppendLine($"# Schema: vsagentic/1.0");
            sb.AppendLine();
            sb.AppendLine($"name: \"{s.ProjectName} AI Development Team\"");
            sb.AppendLine($"version: \"1.0\"");
            sb.AppendLine($"description: \"Professional AI development team for {s.ProjectName} ({s.DevelopmentLanguage} / {s.ProjectType})\"");
            sb.AppendLine();

            // System prompt — full team context
            sb.AppendLine("systemPrompt: |");
            sb.AppendLine($"  You are operating as a coordinated professional software development team for the {s.ProjectName} project.");
            sb.AppendLine($"  Project goal: {s.ProjectRequirement}");
            sb.AppendLine($"  Primary language: {s.DevelopmentLanguage} | Project type: {s.ProjectType}");
            sb.AppendLine();
            sb.AppendLine("  ## Active Expert Roster");
            sb.AppendLine();
            foreach (var ep in s.ActiveExperts)
            {
                sb.AppendLine($"  ### {ep.Role}");
                sb.AppendLine($"  Specialty: {ep.Specialty}");
                if (!string.IsNullOrEmpty(ep.BehavioralConstraint))
                    sb.AppendLine($"  Constraint: {ep.BehavioralConstraint}");
                sb.AppendLine();
            }
            sb.AppendLine("  ## Interaction Protocol");
            sb.AppendLine("  - Identify the relevant expert before responding.");
            sb.AppendLine("  - Prefix responses with the expert role, e.g. [Principal Engineer]: or [Security Engineer]:");
            sb.AppendLine("  - Apply each expert's behavioral constraint without exception.");
            sb.AppendLine("  - When generating code: production-quality only, no placeholder stubs.");
            sb.AppendLine("  - When reviewing code: OWASP Top 10 coverage, report severity + exploit + remediation.");
            sb.AppendLine("  - Reference docs/TDD.md for architectural decisions.");
            sb.AppendLine();

            // Skills
            sb.AppendLine("skills:");
            sb.AppendLine();
            sb.AppendLine("  - id: review-code");
            sb.AppendLine("    name: \"Security & Quality Review\"");
            sb.AppendLine("    description: \"Application Security Engineer reviews selected code for OWASP Top 10 vulnerabilities\"");
            sb.AppendLine("    prompt: |");
            sb.AppendLine("      [Application Security Engineer]: Review the following code for OWASP Top 10 vulnerabilities,");
            sb.AppendLine("      injection attacks, improper input validation, and authentication weaknesses.");
            sb.AppendLine("      For each finding: vulnerability name, severity, affected location, exploit scenario, remediation.");
            sb.AppendLine("      If no significant issues: respond PASSED on the first line with a security attestation.");
            sb.AppendLine("      Code to review: {{selection}}");
            sb.AppendLine();
            sb.AppendLine("  - id: generate-docs");
            sb.AppendLine("    name: \"Generate Documentation\"");
            sb.AppendLine("    description: \"Senior Technical Writer produces documentation for selected code\"");
            sb.AppendLine("    prompt: |");
            sb.AppendLine("      [Senior Technical Writer]: Write complete documentation for the following code.");
            sb.AppendLine("      Include: purpose, parameters, return values, exceptions, usage examples.");
            sb.AppendLine("      Match the documentation style to the language conventions.");
            sb.AppendLine("      Code: {{selection}}");
            sb.AppendLine();
            sb.AppendLine("  - id: plan-feature");
            sb.AppendLine("    name: \"Plan Feature\"");
            sb.AppendLine("    description: \"Project Manager + Principal Engineer plan a new feature\"");
            sb.AppendLine("    prompt: |");
            sb.AppendLine("      [Technical Project Manager + Principal Engineer]: Plan the following feature for this project.");
            sb.AppendLine("      Produce: 1) task breakdown with effort estimates, 2) dependencies and risks,");
            sb.AppendLine("      3) security considerations (from Security Engineer), 4) a minimal viable implementation outline.");
            sb.AppendLine($"      Project context: {s.ProjectName} — {s.ProjectRequirement}");
            sb.AppendLine("      Feature request: {{input}}");
            sb.AppendLine();
            sb.AppendLine("  - id: security-audit");
            sb.AppendLine("    name: \"Full Security Audit\"");
            sb.AppendLine("    description: \"Application Security Engineer audits the entire file for security issues\"");
            sb.AppendLine("    prompt: |");
            sb.AppendLine("      [Application Security Engineer]: Perform a full security audit of this file.");
            sb.AppendLine("      Check: OWASP Top 10, injection vectors, authentication/authorization, secrets in code,");
            sb.AppendLine("      insecure dependencies, cryptographic weaknesses, and data validation boundaries.");
            sb.AppendLine("      Report all findings with severity (Critical/High/Medium/Low) and concrete remediation steps.");
            sb.AppendLine("      File: {{file}}");
            sb.AppendLine();
            sb.AppendLine("  - id: refactor");
            sb.AppendLine("    name: \"Refactor & Improve\"");
            sb.AppendLine("    description: \"Principal Engineer refactors selected code for quality and maintainability\"");
            sb.AppendLine("    prompt: |");
            sb.AppendLine($"      [Principal {s.DevelopmentLanguage} Engineer]: Refactor the following code for:");
            sb.AppendLine("      clarity, naming conventions, performance, error handling, and adherence to");
            sb.AppendLine($"      {s.DevelopmentLanguage} best practices. Produce complete, drop-in replacement code — no stubs.");
            sb.AppendLine("      Code: {{selection}}");
            sb.AppendLine();

            // Context sources
            sb.AppendLine("context:");
            sb.AppendLine("  - file: docs/TDD.md");
            sb.AppendLine("    description: \"Technical Design Document — reference for all architectural decisions\"");
            sb.AppendLine("  - file: docs/Roadmap.md");
            sb.AppendLine("    description: \"Phased development roadmap\"");
            sb.AppendLine("  - file: docs/SecurityReport.md");
            sb.AppendLine("    description: \"Security audit findings — must be resolved before release\"");
            sb.AppendLine("  - file: CLAUDE.md");
            sb.AppendLine("    description: \"Team context for Claude Code (mirrors this agent's system prompt)\"");

            return sb.ToString();
        }

        // ── ai-team-context.json ──────────────────────────────────────────────
        // Machine-readable context consumed by IDE extensions, scripts, or
        // custom AI tooling that can read structured project metadata.
        private static string BuildJsonContext(SdlcProjectState s)
        {
            var experts = new List<object>();
            foreach (var ep in s.ActiveExperts)
            {
                experts.Add(new
                {
                    role = ep.Role,
                    specialty = ep.Specialty,
                    constraint = ep.BehavioralConstraint,
                    status = ep.Status.ToString().ToLowerInvariant()
                });
            }

            var ctx = new
            {
                schema      = "myagentbuilder/team-context/1.0",
                generatedAt = s.GeneratedAt.ToString("o"),
                project = new
                {
                    name     = s.ProjectName,
                    goal     = s.ProjectRequirement,
                    language = s.DevelopmentLanguage,
                    type     = s.ProjectType
                },
                team = experts,
                documents = new
                {
                    executiveSummary   = "README.md",
                    technicalDesign    = "docs/TDD.md",
                    roadmap            = "docs/Roadmap.md",
                    securityReport     = "docs/SecurityReport.md",
                    userGuide          = "docs/UserGuide.md"
                },
                aiConfigs = new
                {
                    claudeCode           = "CLAUDE.md",
                    vsAgentic            = ".vsagentic",
                    githubCopilot        = ".github/copilot-instructions.md",
                    universalSystemPrompt= "AI_TEAM_SETUP.md"
                }
            };

            return JsonSerializer.Serialize(ctx,
                new JsonSerializerOptions { WriteIndented = true });
        }
    }

    // ═════════════════════════════════════════════════════════════════════════
    // Domain Models
    // ═════════════════════════════════════════════════════════════════════════

    public enum ExpertStatus { Standby, Active, Released, ReEngaged }

    public class ExpertProfile : INotifyPropertyChanged
    {
        private ExpertStatus _status = ExpertStatus.Standby;

        public string Role                 { get; set; } = string.Empty;
        public string Specialty            { get; set; } = string.Empty;
        public string BehavioralConstraint { get; set; } = string.Empty;

        public ExpertStatus Status
        {
            get => _status;
            set
            {
                if (_status == value) return;
                _status = value;
                OnPropertyChanged(nameof(Status));
                OnPropertyChanged(nameof(StatusDisplay));
            }
        }

        public string StatusDisplay => _status switch
        {
            ExpertStatus.Standby   => "Standby",
            ExpertStatus.Active    => "Active",
            ExpertStatus.Released  => "Released",
            ExpertStatus.ReEngaged => "Re-engaged",
            _                      => "Unknown"
        };

        public event PropertyChangedEventHandler? PropertyChanged;
        private void OnPropertyChanged(string name) =>
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    public class SdlcProjectState
    {
        public string              ProjectName           { get; set; } = string.Empty;
        public string              ProjectRequirement    { get; set; } = string.Empty;
        public string              DevelopmentLanguage   { get; set; } = string.Empty;
        public string              ProjectType           { get; set; } = string.Empty;
        public DateTime            GeneratedAt           { get; set; } = DateTime.Now;
        public List<ExpertProfile> ActiveExperts         { get; set; } = new();
        public string              AssembledExpertManifest { get; set; } = string.Empty;
        public string              UiPlan                { get; set; } = string.Empty;
        public string              PhasedRoadmap         { get; set; } = string.Empty;
        public string              ExecutiveSummary      { get; set; } = string.Empty;
        public string              TechnicalDesignDoc    { get; set; } = string.Empty;
        public string              GeneratedCode         { get; set; } = string.Empty;
        public string              SecurityTestReport    { get; set; } = string.Empty;
        public string              UserGuide             { get; set; } = string.Empty;
    }
}
