using System;
using System.Reflection;
using dnlib.DotNet;

namespace yetAnotherObfuscator
{
    internal static class ObfuscationPipeline
    {
        public static void Apply(ModuleDefMD module, Assembly assembly, ObfuscationOptions options)
        {
            if (module == null)
                throw new ArgumentNullException(nameof(module));
            if (options == null)
                throw new ArgumentNullException(nameof(options));

            if (options.EncryptStrings)
                ManipulateStrings.PerformStringEncryption(module);

            if (options.Rename)
                ChangeMethodsName.Fire(module, assembly);

            if (options.ScrubMetadata)
                AssemblyMetadataObfuscator.Apply(module);

            if (options.Variables)
                VariableObfuscator.Apply(module);

            if (options.Virtualize)
                VirtualizationObfuscator.Apply(module);

            if (options.Constants)
                ConstantObfuscator.Apply(module);

            if (options.Arithmetic)
                ArithmeticObfuscator.Apply(module);

            if (options.ControlFlow)
                ControlFlow.Apply(module, options.ControlFlowOptions ?? new ControlFlow.ControlFlowOptions());

            if (options.Resources)
                ResourceObfuscator.Apply(module);

            if (options.FakeEh)
                ExceptionObfuscator.Apply(module);
        }
    }
}
