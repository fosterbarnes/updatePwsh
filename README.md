# updatePwsh

C# .NET 10 console updater for pwsh.

<!-- Quick Reference -->
<table border="0">
<tbody>
<tr>
<td valign="top"><a href="https://github.com/fosterbarnes/updatePwsh/releases/download/v0.0.1/updatePwsh_v0.0.1_windows-x64.zip"><img src="https://raw.githubusercontent.com/fosterbarnes/res/main/btn/x64Portable.svg" width="180" height="auto" alt="Windows x64 portable ZIP"/></a></td>
<td valign="top"><a href="https://github.com/fosterbarnes/updatePwsh/releases/download/v0.0.1/updatePwsh_v0.0.1_windows-x86.zip"><img src="https://raw.githubusercontent.com/fosterbarnes/res/main/btn/x86Portable.svg" width="180" height="auto" alt="Windows x86 portable ZIP"/></a></td>
<td valign="top"><a href="https://github.com/fosterbarnes/updatePwsh/releases/download/v0.0.1/updatePwsh_v0.0.1_windows-arm64.zip"><img src="https://raw.githubusercontent.com/fosterbarnes/res/main/btn/arm64Portable.svg" width="180" height="auto" alt="Windows arm64 portable ZIP"/></a></td>
</tr>
</tbody>
</table>
<!-- End Quick Reference -->

## Usage

Run `updatePwsh.exe`. It checks for the latest stable PowerShell 7 release and installs it if yours is older.

- Asks for administrator permission
- Asks before closing open PowerShell and WezTerm windows
- `updatePwsh.exe -force` reinstalls even when you're already up to date

## Requirements

- Windows
- .NET 10 runtime
