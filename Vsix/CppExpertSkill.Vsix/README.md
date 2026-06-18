CppExpertSkill VSIX scaffold
=================================

This folder contains a scaffold for a Visual Studio VSIX extension that registers a command
to run the CppExpertSkill (Tools.CppExpertSkill.CppExpertSkillRunner.Execute).

Notes:
- This is a scaffold and is not added to the current solution (.slnx). To build and install,
  create a Visual Studio VSIX project and add these files, or open the folder in Visual Studio
  and convert to a VSIX project.
- The command package class (CppExpertPackage) and the command (CppSuggestNextExpertCommand)
  are provided as typical VSIX AsyncPackage patterns. Replace GUIDs and IDs with values
  required for your VSIX registration and update the .vsixmanifest accordingly.

Files:
- CppExpertPackage.cs - AsyncPackage implementation
- CppSuggestNextExpertCommand.cs - Command handler that calls the runner
- extension.vsixmanifest - basic manifest template

To integrate into your solution:
1. Create a new VSIX Project (Extensibility -> VSIX Project) compatible with Visual Studio 2022/2026.
2. Add the CppExpertPackage.cs and CppSuggestNextExpertCommand.cs files to the project.
3. Update the Package registration attributes and command GUID/IDs in the .vsct/CommandTable.
4. Add a reference to the Tools.CppExpertSkill project or include the runner files directly.
5. Build the VSIX and install into Visual Studio to get the command in the menu/command palette.
