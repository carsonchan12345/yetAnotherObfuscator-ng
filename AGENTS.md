# Agent Guide

Keep these rules in mind while working on this project:

1. **Consult dnlib guidance** – Review https://context7.com/0xd4d/dnlib/llms.txt before touching IL so instruction and metadata invariants are respected.
2. **Respect feature flags** – Obfuscation passes must stay optional and be controlled via the existing CLI switches (e.g., `--cf-*`, `--const`, `--resources`).
3. **Preserve safety guards** – Avoid renaming compiler-generated members, virtual overrides, delegates, or methods with exception handlers unless the pass explicitly handles them.
4. **Maintain tests** – Every new feature or regression fix must come with a unit test in `tests/YetAnotherObfuscator.Tests`, and `dotnet test` must stay green.
5. **Validate stack usage** – After inserting IL, adjust `MaxStack` as needed and ensure the verifier will accept the method.
6. **Handle resources carefully** – When obfuscating constants or embedded resources, inject helper/decryptor code once, key it correctly, and ensure reflection-based lookups still succeed.
7. **Update documentation** – Any user-facing change (flags, behavior, limitations) must be reflected in `README.md` so users know how to invoke the feature.

These guardrails keep future work aligned with the current architecture.
- Before handing changes back, build and run the sample app (`dotnet build samples/SampleApp/SampleApp.csproj`) through the obfuscator and confirm the obfuscated executable still runs without errors.
- Before handing changes back, build and run the sample app (`dotnet build samples/SampleApp/SampleApp.csproj`) through the obfuscator and confirm the obfuscated executable still runs without errors.
