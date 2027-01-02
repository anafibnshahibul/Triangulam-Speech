Contributing to Triangulam Speech
Thank you for your interest in contributing! Triangulam Speech is an
open-source project, and contributions of all kinds are welcome ---
code, documentation, translations, testing, and feedback.
How to Contribute
1. Fork the Repository
Create your own fork of the project and clone it locally:
git clone https://github.com/anafibnshahibul/Triangulam-Speech.git
2. Create a Feature Branch
Use a descriptive branch name:
git checkout -b feature/improve-ocr
3. Follow Coding Standards
- Use the formatting rules defined in .editorconfig.
- Keep code readable and well-commented.
- Write clear commit messages.
4. Add Tests When Possible
If your change affects core logic, please add or update tests in:
tests/TriangulamSpeech.Tests/
5. Submit a Pull Request
Push your branch and open a PR against the main branch. Include:
- A clear description of the change.
- Screenshots if UI changes are involved.
- Any known limitations or follow-up work.
Development Setup
Requirements
- .NET 8 SDK
- Python 3.10+ (for backend utilities)
- VS Code or JetBrains Rider recommended
Build Commands
dotnet build TriangulamSpeech.sln
dotnet test
Running Apps
Windows WPF:
dotnet run --project src/TriangulamSpeech.Windows
Linux Avalonia:
dotnet run --project src/TriangulamSpeech.Linux
Code of Conduct
Be respectful, constructive, and collaborative. Harassment or
discrimination will not be tolerated.
Reporting Issues
Use the GitHub Issues page to report bugs or request features. Please
include:
- OS and version
- Steps to reproduce
- Logs or screenshots if relevant
Licensing
By contributing, you agree that your contributions will be licensed
under the GNU General Public License version 3 (GPLv3), the same license
as the project.

Thank you for helping improve Triangulam Speech!
