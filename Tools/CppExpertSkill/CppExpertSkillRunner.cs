using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Windows;
using Microsoft.AgentFramework;

namespace Tools.CppExpertSkill
{
    // Simple skill runner used by .vsagentic manifest. This is a scaffold you can integrate into
    // a Visual Studio extension or a command host that calls the static Execute method.
    public static class CppExpertSkillRunner
    {
        // Entry point referenced by .vsagentic manifest
        public static async Task Execute(string developmentLanguage = null, string projectType = null)
        {
            try
            {
                // Prefer DTE-based lookup when possible
                var tdd = TryFindTddUsingDte() ?? FindTechnicalDesignDocument();
                if (string.IsNullOrEmpty(tdd))
                {
                    System.Windows.MessageBox.Show("Could not locate a Technical Design Document (.md) in the workspace.", "Cpp Expert Skill", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                var tddText = File.ReadAllText(tdd);

                developmentLanguage ??= "C++";
                projectType ??= "Console EXE";

                var prompt = new StringBuilder();
                prompt.AppendLine("You are an expert system that recommends which specialist should be involved next in a software project.");
                prompt.AppendLine($"Primary development language: {developmentLanguage}");
                prompt.AppendLine($"Project type: {projectType}");
                prompt.AppendLine("Based on the Technical Design Document, propose up to 6 candidate experts. For each candidate output a single line in the format: 'Role - One sentence justification'.");
                prompt.AppendLine();
                prompt.AppendLine("TDD:");
                prompt.AppendLine(tddText);

                var rawPrompt = prompt.ToString();

                // Ask the agent to return a structured JSON array when possible
                var instructionedPrompt = new StringBuilder();
                instructionedPrompt.AppendLine("Respond in JSON only. Output a JSON array of objects, each object with properties: role (string), justification (string). Example:\n[");
                instructionedPrompt.AppendLine("  { \"role\": \"Build Engineer\", \"justification\": \"Experienced in CI, build toolchain and packaging\" },");
                instructionedPrompt.AppendLine("  { \"role\": \"Security Analyst\", \"justification\": \"Focus on input validation and fuzz testing\" }\n]");
                instructionedPrompt.AppendLine();
                instructionedPrompt.AppendLine(rawPrompt);

                var raw = await SendPromptWithRetry("ExpertSelectorAgent", instructionedPrompt.ToString(), 3);

                // Try to parse JSON first
                var suggestions = ParseSuggestionsFromJson(raw);
                if (suggestions.Count == 0)
                {
                    // Fallback to plain-text parsing
                    suggestions = ParseSuggestions(raw);
                }

                if (suggestions.Count == 0)
                {
                    System.Windows.MessageBox.Show("Agent returned no suggestions.", "Cpp Expert Skill", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                // Show a simple selection dialog to the user
                var dlg = new NextExpertDialog(suggestions);
                var res = dlg.ShowDialog();
                if (res == true)
                {
                    var selected = dlg.SelectedExpert ?? suggestions.First();
                    var outPath = Path.Combine(Path.GetDirectoryName(tdd) ?? Directory.GetCurrentDirectory(), "SelectedNextExpert.txt");
                    File.WriteAllText(outPath, selected);
                    System.Windows.MessageBox.Show($"Selected expert: {selected}\nSaved to: {outPath}", "Cpp Expert Skill", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show($"CppExpertSkill failed: {ex.Message}", "Cpp Expert Skill", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private static string FindTechnicalDesignDocument()
        {
            // Search for likely filenames in the current directory and subdirectories
            var root = Directory.GetCurrentDirectory();
            var candidates = Directory.EnumerateFiles(root, "*.md", SearchOption.AllDirectories)
                .Where(f => Path.GetFileName(f).IndexOf("technical", StringComparison.OrdinalIgnoreCase) >= 0 || Path.GetFileName(f).IndexOf("design", StringComparison.OrdinalIgnoreCase) >= 0)
                .ToList();

            return candidates.FirstOrDefault();
        }

        private static string TryFindTddUsingDte()
        {
            try
            {
                // Try to get the running Visual Studio DTE from the ROT
                var progIds = new[] { "VisualStudio.DTE.18.0", "VisualStudio.DTE.17.0", "VisualStudio.DTE" };
                object dteObj = null;
                foreach (var pid in progIds)
                {
                    try
                    {
                        // Use COM API to get running object table entry for DTE
                        dteObj = GetRunningObject(pid);
                        if (dteObj != null) break;
                    }
                    catch { }
                }

                if (dteObj == null) return null;

                dynamic dte = dteObj;
                try
                {
                    var sol = dte.Solution;
                    foreach (var proj in sol.Projects)
                    {
                        var project = proj as dynamic;
                        var item = FindMdInProjectItems(project.ProjectItems);
                        if (!string.IsNullOrEmpty(item)) return item;
                    }
                }
                catch { }
            }
            catch { }
            return null;
        }

        private static string FindMdInProjectItems(dynamic items)
        {
            if (items == null) return null;
            try
            {
                foreach (var it in items)
                {
                    dynamic item = it;
                    try
                    {
                        string name = item.Name as string;
                        string filePath = null;
                        try { filePath = item.FileNames[1] as string; } catch { }
                        if (!string.IsNullOrEmpty(filePath) && filePath.EndsWith(".md", StringComparison.OrdinalIgnoreCase)
                            && (name.IndexOf("technical", StringComparison.OrdinalIgnoreCase) >= 0 || name.IndexOf("design", StringComparison.OrdinalIgnoreCase) >= 0))
                        {
                            return filePath;
                        }

                        // Recurse into nested items
                        var nested = FindMdInProjectItems(item.ProjectItems);
                        if (!string.IsNullOrEmpty(nested)) return nested;
                    }
                    catch { }
                }
            }
            catch { }
            return null;
        }

        // Attempt to obtain a running COM object from the Running Object Table (ROT) by moniker name.
        private static object GetRunningObject(string monikerName)
        {
            try
            {
                IRunningObjectTable rot;
                IEnumMoniker enumMoniker;
                var res = GetRunningObjectTable(0, out rot);
                if (res != 0 || rot == null) return null;

                rot.EnumRunning(out enumMoniker);
                enumMoniker.Reset();
                IMoniker[] monikers = new IMoniker[1];
                IntPtr fetched = IntPtr.Zero;
                while (enumMoniker.Next(1, monikers, fetched) == 0)
                {
                    IBindCtx bindCtx;
                    CreateBindCtx(0, out bindCtx);
                    string displayName;
                    monikers[0].GetDisplayName(bindCtx, null, out displayName);
                    if (displayName != null && displayName.IndexOf(monikerName, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        object comObj;
                        rot.GetObject(monikers[0], out comObj);
                        return comObj;
                    }
                }
            }
            catch { }
            return null;
        }

        #region COM Interop for ROT
        [System.Runtime.InteropServices.DllImport("ole32.dll")]
        private static extern int CreateBindCtx(int reserved, out IBindCtx ppbc);

        [System.Runtime.InteropServices.DllImport("ole32.dll")]
        private static extern int GetRunningObjectTable(int reserved, out IRunningObjectTable pprot);

        [System.Runtime.InteropServices.ComImport, System.Runtime.InteropServices.InterfaceType(System.Runtime.InteropServices.ComInterfaceType.InterfaceIsIUnknown), System.Runtime.InteropServices.Guid("0000000f-0000-0000-C000-000000000046")]
        private interface IBindCtx { }

        [System.Runtime.InteropServices.ComImport, System.Runtime.InteropServices.InterfaceType(System.Runtime.InteropServices.ComInterfaceType.InterfaceIsIUnknown), System.Runtime.InteropServices.Guid("00000010-0000-0000-C000-000000000046")]
        private interface IRunningObjectTable
        {
            void Register(int grfFlags, [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.IUnknown)] object punkObject, IMoniker pmkObjectName, out int pdwRegister);
            void Revoke(int dwRegister);
            void IsRunning(IMoniker pmkObjectName);
            void GetObject(IMoniker pmkObjectName, [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.IUnknown)] out object ppunkObject);
            void NoteChangeTime(int dwRegister, System.Runtime.InteropServices.ComTypes.FILETIME pfiletime);
            void GetTimeOfLastChange(IMoniker pmkObjectName, out System.Runtime.InteropServices.ComTypes.FILETIME pfiletime);
            void EnumRunning(out IEnumMoniker ppenumMoniker);
        }

        [System.Runtime.InteropServices.ComImport, System.Runtime.InteropServices.InterfaceType(System.Runtime.InteropServices.ComInterfaceType.InterfaceIsIUnknown), System.Runtime.InteropServices.Guid("00000102-0000-0000-C000-000000000046")]
        private interface IEnumMoniker
        {
            [System.Runtime.InteropServices.PreserveSig]
            int Next(int celt, [System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.LPArray, SizeParamIndex = 0)] IMoniker[] rgelt, IntPtr pceltFetched);
            void Skip(int celt);
            void Reset();
            void Clone(out IEnumMoniker ppenum);
        }

        [System.Runtime.InteropServices.ComImport, System.Runtime.InteropServices.InterfaceType(System.Runtime.InteropServices.ComInterfaceType.InterfaceIsIUnknown), System.Runtime.InteropServices.Guid("0000000f-0000-0000-C000-000000000046")]
        private interface IMoniker
        {
            void GetClassID(out Guid pClassID);
            void IsDirty();
            void Load(object pStm);
            void Save(object pStm);
            void GetSizeMax(out long pcbSize);
            void BindToObject(IBindCtx pbc, IMoniker pmkToLeft, ref Guid riidResult, out IntPtr ppvResult);
            void BindToStorage(IBindCtx pbc, IMoniker pmkToLeft, ref Guid riid, out IntPtr ppvObj);
            void Reduce(IBindCtx pbc, int dwReduceHowFar, ref IMoniker ppmkToLeft, out IMoniker ppmkReduced);
            void ComposeWith(IMoniker pmkRight, bool fOnlyIfNotGeneric, out IMoniker ppmkComposite);
            void Enum(bool fForward, out IEnumMoniker ppenumMoniker);
            void IsEqual(IMoniker pmkOtherMoniker);
            void Hash(out int pdwHash);
            void IsRunning(IBindCtx pbc, IMoniker pmkToLeft, IMoniker pmkNewlyRunning);
            void GetTimeOfLastChange(IBindCtx pbc, IMoniker pmkToLeft, out System.Runtime.InteropServices.ComTypes.FILETIME pFileTime);
            void Inverse(out IMoniker ppmk);
            void CommonPrefixWith(IMoniker pmkOther, out IMoniker ppmkPrefix);
            void RelativePathTo(IMoniker pmkOther, out IMoniker ppmkRelPath);
            void GetDisplayName(IBindCtx pbc, IMoniker pmkToLeft, out string ppszDisplayName);
            void ParseDisplayName(IBindCtx pbc, IMoniker pmkToLeft, string pszDisplayName, out int pchEaten, out IMoniker ppmkOut);
            void IsSystemMoniker(out int pdwMksys);
        }
        #endregion

        private static List<string> ParseSuggestions(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return new List<string>();
            var lines = raw.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(l => l.Trim()).Where(l => l.Length > 0).ToList();

            // Try to filter lines that look like suggestions (contain '-' or ':' or '–')
            var suggestions = lines.Where(l => l.Contains("-") || l.Contains(":") || l.Contains("–") || l.Length < 200).Take(8).ToList();
            if (suggestions.Count == 0 && lines.Count > 0) suggestions = lines.Take(6).ToList();
            return suggestions;
        }

        private static List<string> ParseSuggestionsFromJson(string raw)
        {
            var list = new List<string>();
            if (string.IsNullOrWhiteSpace(raw)) return list;
            try
            {
                // Attempt to find the first JSON array in the response
                var start = raw.IndexOf('[');
                var end = raw.LastIndexOf(']');
                if (start >= 0 && end > start)
                {
                    var json = raw.Substring(start, end - start + 1);
                    var doc = System.Text.Json.JsonDocument.Parse(json);
                    if (doc.RootElement.ValueKind == System.Text.Json.JsonValueKind.Array)
                    {
                        foreach (var el in doc.RootElement.EnumerateArray())
                        {
                            var role = el.GetProperty("role").GetString();
                            var justification = el.GetProperty("justification").GetString();
                            if (!string.IsNullOrEmpty(role)) list.Add($"{role} - {justification}");
                        }
                    }
                }
            }
            catch { }
            return list;
        }

        private static async Task<string> SendPromptWithRetry(string agentType, string prompt, int maxAttempts)
        {
            int attempt = 0;
            int delayMs = 1000;
            while (attempt < maxAttempts)
            {
                attempt++;
                try
                {
                    var result = await AgentClient.SendPromptAsync(agentType, prompt);
                    if (!string.IsNullOrEmpty(result)) return result;
                }
                catch (Exception ex)
                {
                    // log and continue to retry
                    try { File.AppendAllText(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MyAgentBuilder", "agent_retries.log"), $"Attempt {attempt} failed: {ex}\n"); } catch { }
                }

                await Task.Delay(delayMs);
                delayMs *= 2; // exponential backoff
            }
            return string.Empty;
        }
    }
}
