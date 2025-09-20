using dnlib.DotNet;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;

namespace yetAnotherObfuscator {
    public static class ChangeMethodsName {
        private static readonly char[] IdentifierChars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789".ToCharArray();
        private static readonly Random RandomGenerator = new Random();

        public static void Fire(ModuleDefMD moduleDef, Assembly assembly) {
            _ = assembly; // assembly reference not needed for rename logic

            Console.WriteLine("[+] Renaming symbols (namespaces, types, methods, fields)");

            IEnumerable<TypeDef> types = moduleDef.GetTypes();
            var usedTypeNames = new HashSet<string>(moduleDef.Types
                .Select(t => GetSafeName(t.Name))
                .Where(n => !string.IsNullOrEmpty(n)), StringComparer.Ordinal);
            var usedNamespaces = new HashSet<string>(moduleDef.Types
                .Select(t => GetSafeName(t.Namespace))
                .Where(n => !string.IsNullOrEmpty(n)), StringComparer.Ordinal);
            var namespaceMap = new Dictionary<string, string>(StringComparer.Ordinal);
            string assemblyRoot = moduleDef.Assembly != null ? GetSafeName(moduleDef.Assembly.Name) : string.Empty;

            foreach (TypeDef type in types.ToList()) {
                string safeNamespace = GetSafeName(type.Namespace);
                if (!string.IsNullOrEmpty(safeNamespace)) {
                    if (namespaceMap.TryGetValue(safeNamespace, out var mappedNamespace)) {
                        type.Namespace = mappedNamespace;
                    }
                    else if (ShouldRenameNamespace(type, safeNamespace, assemblyRoot)) {
                        string newNamespace = GenerateUniqueName(usedNamespaces);
                        namespaceMap[safeNamespace] = newNamespace;
                        type.Namespace = newNamespace;
                    }
                }

                if (!ShouldRenameType(type))
                    continue;

                type.Name = GenerateUniqueName(usedTypeNames);

                RenameMethods(type);
                RenameFields(type);
            }
        }

        private static void RenameMethods(TypeDef type) {
            if (!type.HasMethods)
                return;

            if (type.BaseType != null && type.BaseType.FullName == "System.MulticastDelegate")
                return; // delegate invoke signatures must keep names

            var usedNames = new HashSet<string>(type.Methods
                .Select(m => GetSafeName(m.Name))
                .Where(n => !string.IsNullOrEmpty(n)), StringComparer.Ordinal);

            foreach (var method in type.Methods.ToList()) {
                if (!ShouldRenameMethod(method))
                    continue;

                method.Name = GenerateUniqueName(usedNames);
            }
        }

        private static void RenameFields(TypeDef type) {
            if (!type.HasFields)
                return;

            var usedNames = new HashSet<string>(type.Fields
                .Select(f => GetSafeName(f.Name))
                .Where(n => !string.IsNullOrEmpty(n)), StringComparer.Ordinal);

            foreach (var field in type.Fields.ToList()) {
                if (!ShouldRenameField(field))
                    continue;

                field.Name = GenerateUniqueName(usedNames);
            }
        }

        private static bool ShouldRenameType(TypeDef type) {
            if (type == null)
                return false;
            if (type.IsGlobalModuleType)
                return false;
            if (UTF8String.IsNullOrEmpty(type.Name))
                return false;
            var name = GetSafeName(type.Name);
            if (!string.IsNullOrEmpty(name) && name.StartsWith("<", StringComparison.Ordinal))
                return false; // compiler generated
            if (type.FullName == "<Module>")
                return false;
            return true;
        }

        private static bool ShouldRenameNamespace(TypeDef type, string safeNamespace, string assemblyRoot) {
            if (string.IsNullOrEmpty(safeNamespace))
                return false;
            if (type.IsGlobalModuleType)
                return false;
            if (type.DeclaringType != null)
                return false; // nested type will inherit mapped namespace
            if (string.IsNullOrEmpty(assemblyRoot))
                return false;
            if (!safeNamespace.StartsWith(assemblyRoot, StringComparison.Ordinal))
                return false;
            if (safeNamespace.StartsWith("System", StringComparison.Ordinal) ||
                safeNamespace.StartsWith("Microsoft", StringComparison.Ordinal) ||
                safeNamespace.StartsWith("Mono", StringComparison.Ordinal))
                return false;
            return true;
        }

        private static bool ShouldRenameMethod(MethodDef method) {
            if (method == null)
                return false;
            if (method.IsConstructor || method.IsStaticConstructor)
                return false;
            if (method.IsVirtual)
                return false;
            if (method.IsAbstract)
                return false;
            var name = GetSafeName(method.Name);
            if (string.Equals(name, "Main", StringComparison.Ordinal))
                return false;
            if (method.IsSpecialName || method.IsRuntimeSpecialName)
                return false;
            if (method.HasCustomAttributes && method.CustomAttributes.Any(a => a.AttributeType.Name == "DllImportAttribute"))
                return false;
            if (method.IsPinvokeImpl)
                return false;
            if (method.HasImplMap)
                return false;
            if (!string.IsNullOrEmpty(name) && name.StartsWith("<", StringComparison.Ordinal))
                return false;
            return true;
        }

        private static bool ShouldRenameField(FieldDef field) {
            if (field == null)
                return false;
            if (field.IsLiteral && field.HasConstant)
                return false;
            if (field.IsSpecialName || field.IsRuntimeSpecialName)
                return false;
            var name = GetSafeName(field.Name);
            if (!string.IsNullOrEmpty(name) && name.StartsWith("<", StringComparison.Ordinal))
                return false;
            if (field.DeclaringType != null && field.DeclaringType.IsEnum && string.Equals(name, "value__", StringComparison.Ordinal))
                return false;
            return true;
        }

        private static string GenerateUniqueName(HashSet<string> used) {
            string candidate;
            do {
                candidate = GetRandomIdentifier(RandomGenerator.Next(8, 14));
            } while (used.Contains(candidate));

            used.Add(candidate);
            return candidate;
        }

        private static string GetRandomIdentifier(int length) {
            var buffer = new char[length];
            for (int i = 0; i < length; i++)
                buffer[i] = IdentifierChars[RandomGenerator.Next(IdentifierChars.Length)];
            return new string(buffer);
        }

        private static string GetSafeName(UTF8String value) {
            return UTF8String.IsNullOrEmpty(value) ? string.Empty : value.String;
        }
    }
}
