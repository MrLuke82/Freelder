# Contributing

Use a separate branch for changes. Keep the existing safety checks intact and add regression tests for new behaviour. Source files are C#; the build uses the .NET Framework compiler on Windows. Run `Test_Freelder.cmd` and `Build_Freelder.cmd`, then perform the relevant manual checks on disposable files. Include concise descriptions of changes and test results. Do not attach confidential data, API keys, personal reports or production files.

For changes to deletion or process termination, describe the identity checks and failure cases. Never test destructive operations on system files or important documents. Keep source and script files free of comments; explanations belong in the documentation.
