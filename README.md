# yetAnotherObfuscator-NG

A customised version of the original. I tried this during the red team engagement. It is not a one-click bypass tool, but it works well at obfuscating the .NET payloads used for in-memory injection, such as loaded by variants of NetLoader (https://github.com/Flangvik/NetLoader
) and Cobalt Strike BOF InlineExecute-Assembly. That significantly lower the chance of detection during memory scans against mainstream EDR.

This version added extra obfuscation on top of the original project, including:
- Control flow obfuscation (with selectable techniques)
- Symbol + namespace obfuscation (types, methods, fields, and namespaces)
- Assembly metadata anonymisation (assembly name, module name, title/description/product strings) (opt-in via `--scrub-metadata`)
- Integer constant and embedded resource protection (opt-in)
- Optional IL virtualization via custom interpreter (opt-in)


### Usage

Drag and drop the C# exe into `yetAnotherObfuscator.exe` or run from the command line:

```powershell
.\yetAnotherObfuscator.exe <PATH_TO_EXE> [--control-flow|--cf-*] [--const] [--resources] [--virtualize] [--arith] [--fake-eh] [--no-variables] [--no-strings] [--no-rename]
```

Options:
- `--control-flow` (alias `--cf`) enables control-flow obfuscation. With no extra flags it turns on all techniques below.
- `--cf-opaque`, `--cf-split`, `--cf-branch`, `--cf-exception` let you enable individual control-flow techniques.
- `--cf-all` is a convenience flag equivalent to providing those `--cf-*` switches.
- `--const` enables integer constant obfuscation (literals are encoded and recovered at runtime).
- `--resources` encrypts embedded managed resources, renames them, and injects a decryptor.
- `--arith` turns on arithmetic instruction substitution.
- `--fake-eh` inserts fake exception handlers into eligible methods.
- `--virtualize` (alias `--vm`) virtualizes eligible methods through a custom interpreter.
- `--scrub-metadata` randomises assembly/module identifiers and common Assembly* attributes. Default is off to preserve signer metadata; use `--no-scrub-metadata` to force disable.
- `--no-variables` disables parameter/local variable renaming (enabled by default).
- `--no-strings` disables string encryption.
- `--no-rename` disables class renaming and automatically turns off metadata scrubbing.

If only a path is provided, the defaults apply (string encryption + class renaming enabled; metadata scrubbing disabled; control flow disabled). Constant/resource obfuscation and virtualization are opt-in via `--const`, `--resources`, and `--virtualize`.




### Sample Application

A ready-made console app lives under `samples/SampleApp`. Build it with `dotnet build samples/SampleApp/SampleApp.csproj`, then point the obfuscator at the produced `SampleApp.exe` to verify that the obfuscated binary still runs without errors.
