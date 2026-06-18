using System;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.VisualStudio.Shell;

namespace CppExpertSkill.Vsix
{
    // NOTE: This file is a scaffold. To use it, add it to a VSIX project and update GUIDs and resources.
    [PackageRegistration(UseManagedResourcesOnly = true, AllowsBackgroundLoading = true)]
    [InstalledProductRegistration("Cpp Expert Skill", "Suggest next expert based on TDD", "1.0")] // Info shown in Help/About
    [Guid(PackageGuidString)]
    public sealed class CppExpertPackage : AsyncPackage
    {
        public const string PackageGuidString = "d3f9f3a2-0000-4a2b-9c55-xxxxxxxxxxxx";

        protected override System.Threading.Tasks.Task InitializeAsync(CancellationToken cancellationToken, IProgress<ServiceProgressData> progress)
        {
            // Register commands here (see CppSuggestNextExpertCommand)
            return base.InitializeAsync(cancellationToken, progress);
        }
    }
}
