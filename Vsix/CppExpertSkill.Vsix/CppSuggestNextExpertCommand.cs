using System;
using System.ComponentModel.Design;
using System.Threading.Tasks;
using Microsoft.VisualStudio.Shell;

namespace CppExpertSkill.Vsix
{
    // Command handler scaffold. Add to a VSIX project and update CommandSet and CommandId to match .vsct entries.
    internal sealed class CppSuggestNextExpertCommand
    {
        public const int CommandId = 0x0100;
        public static readonly Guid CommandSet = new Guid("a8b9c3d4-0000-4b2a-8d66-xxxxxxxxxxxx");

        private readonly AsyncPackage package;

        private CppSuggestNextExpertCommand(AsyncPackage package, OleMenuCommandService commandService)
        {
            this.package = package ?? throw new ArgumentNullException(nameof(package));

            var menuCommandID = new CommandID(CommandSet, CommandId);
            var menuItem = new MenuCommand(this.Execute, menuCommandID);
            commandService.AddCommand(menuItem);
        }

        public static async Task InitializeAsync(AsyncPackage package)
        {
            // Switch to main thread as we access VS services
            await ThreadHelper.JoinableTaskFactory.SwitchToMainThreadAsync(package.DisposalToken);
            var commandService = await package.GetServiceAsync(typeof(IMenuCommandService)) as OleMenuCommandService;
            new CppSuggestNextExpertCommand(package, commandService);
        }

        private void Execute(object sender, EventArgs e)
        {
            // Run the existing runner in a background task
            System.Threading.Tasks.Task.Run(async () =>
            {
                try
                {
                    // Optionally determine language/project type from VS context before calling
                    await Tools.CppExpertSkill.CppExpertSkillRunner.Execute();
                }
                catch (Exception ex)
                {
                    System.Windows.MessageBox.Show($"Command failed: {ex.Message}", "CppSuggestNextExpert", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
                }
            });
        }
    }
}
