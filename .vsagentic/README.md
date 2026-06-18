Cpp Expert Selector Skill
=========================

This folder contains a scaffold for a .vsagentic skill that recommends the next expert to involve
in a primarily C++ project, based on a Technical Design Document (TDD) markdown file found in the workspace.

Files:
- CppExpertSkill.vsagentic.json - skill manifest (command id: Cpp.SuggestNextExpert)
- Tools/CppExpertSkill/CppExpertSkillRunner.cs - C# runner that calls AgentClient and shows a selection dialog
- Tools/CppExpertSkill/NextExpertDialog.xaml(.cs) - simple WPF dialog used to pick the recommended expert

How it works
- The runner searches the workspace for a markdown file with "technical" or "design" in its name.
- It sends the document to the AgentClient (ExpertSelectorAgent) with a prompt requesting candidate experts.
- The agent response is parsed into suggestion lines, presented to the user, and the selected expert is written to SelectedNextExpert.txt next to the TDD.

Integration
- To use this skill inside Visual Studio, implement a command that calls Tools.CppExpertSkill.CppExpertSkillRunner.Execute().
- The current AgentClient shim will try to use a real Microsoft.AgentFramework at runtime if available; otherwise the shim returns a deterministic stub.
