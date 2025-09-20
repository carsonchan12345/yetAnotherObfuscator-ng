using System;
using System.Linq;
using dnlib.DotNet;

namespace yetAnotherObfuscator
{
    public static class AssemblyMetadataObfuscator
    {
        private static readonly char[] IdentifierChars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789".ToCharArray();
        private static readonly Random Randomizer = new Random();

        public static void Apply(ModuleDef module)
        {
            if (module == null || module.Assembly == null)
                return;

            var assembly = module.Assembly;
            string newName = GenerateIdentifier(Randomizer.Next(10, 16));
            assembly.Name = new UTF8String(newName);

            string extension = module.Kind == ModuleKind.Dll ? ".dll" : ".exe";
            string moduleName = newName + extension;
            module.Name = moduleName;
            if (assembly.ManifestModule != null)
                assembly.ManifestModule.Name = moduleName;

            if (assembly.Modules != null)
            {
                foreach (var mod in assembly.Modules)
                    mod.Name = moduleName;
            }

            UpdateAttributes(assembly, newName);
        }

        private static void UpdateAttributes(AssemblyDef assembly, string newName)
        {
            var targets = new[]
            {
                "System.Reflection.AssemblyTitleAttribute",
                "System.Reflection.AssemblyDescriptionAttribute",
                "System.Reflection.AssemblyProductAttribute",
                "System.Reflection.AssemblyCompanyAttribute",
                "System.Reflection.AssemblyCopyrightAttribute",
                "System.Reflection.AssemblyTrademarkAttribute",
                "System.Reflection.AssemblyFileVersionAttribute",
                "System.Reflection.AssemblyInformationalVersionAttribute"
            };

            foreach (var attribute in assembly.CustomAttributes)
            {
                if (attribute.ConstructorArguments.Count == 0)
                    continue;

                var typeFullName = attribute.AttributeType.FullName;
                if (!targets.Contains(typeFullName))
                    continue;

                string replacement = typeFullName.EndsWith("VersionAttribute", StringComparison.Ordinal)
                    ? GenerateVersion()
                    : GenerateIdentifier(Randomizer.Next(10, 18));

                attribute.ConstructorArguments[0] = new CAArgument(attribute.ConstructorArguments[0].Type, replacement);
            }
        }

        private static string GenerateIdentifier(int length)
        {
            var buffer = new char[length];
            for (int i = 0; i < length; i++)
                buffer[i] = IdentifierChars[Randomizer.Next(IdentifierChars.Length)];
            return new string(buffer);
        }

        private static string GenerateVersion()
        {
            return string.Format("{0}.{1}.{2}.{3}",
                Randomizer.Next(0, 10),
                Randomizer.Next(0, 10),
                Randomizer.Next(0, 10),
                Randomizer.Next(0, 10));
        }
    }
}
