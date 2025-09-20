# yetAnotherObfuscator

A C# obfuscator tool that can bypass Windows Defender antivirus. I made this tool mainly as an excuse to learn more about C# and how obfuscators function.

This is an **alpha** release, so expect some nice bugs.

![image info](./img/demo.png)

### Usage

Drag and drop the C# exe into `yetAnotherObfuscator.exe` or run from the command line:

```powershell
.\yetAnotherObfuscator.exe <PATH_TO_EXE> [--control-flow] [--no-strings] [--no-rename]
```

Options:
- `--control-flow` (alias `--cf`) enables control-flow obfuscation. With no extra flags it turns on all techniques below.
- `--cf-opaque`, `--cf-split`, `--cf-branch`, `--cf-exception` let you enable individual control-flow techniques.
- `--cf-all` is a convenience flag equivalent to providing those `--cf-*` switches.
- `--no-strings` disables string encryption.
- `--no-rename` disables class renaming.

If only a path is provided, the defaults apply (string encryption + class renaming enabled; control flow disabled).

### Contributors ✨

@Resit
