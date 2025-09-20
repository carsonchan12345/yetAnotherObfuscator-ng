using System;
using System.Collections.Generic;
using System.Linq;
using dnlib.DotNet;

namespace yetAnotherObfuscator
{
    public static class VariableObfuscator
    {
        private static readonly char[] IdentifierChars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789".ToCharArray();
        private static readonly Random Randomizer = new Random();

        public static void Apply(ModuleDef module)
        {
            if (module == null)
                return;

            foreach (var type in module.GetTypes())
            {
                if (type == null || !type.HasMethods)
                    continue;

                foreach (var method in type.Methods)
                {
                    if (!method.HasBody)
                        continue;

                    RenameParameters(method);
                    RenameLocals(method);
                }
            }
        }

        private static void RenameParameters(MethodDef method)
        {
            if (!method.HasParamDefs && method.Parameters.All(p => string.IsNullOrEmpty(p.Name)))
                return;

            if (method.IsConstructor || method.IsStaticConstructor || method.IsAbstract || method.IsVirtual)
                return;
            if (method.IsPinvokeImpl || method.HasImplMap)
                return;

            var used = new HashSet<string>(StringComparer.Ordinal);
            foreach (var param in method.Parameters)
            {
                if (param == null || param.IsReturnTypeParameter || param.IsHiddenThisParameter)
                    continue;
                var safeName = GetSafeName(param.Name);
                if (!string.IsNullOrEmpty(safeName))
                    used.Add(safeName);
            }

            foreach (var param in method.Parameters)
            {
                if (param == null || param.IsReturnTypeParameter || param.IsHiddenThisParameter)
                    continue;

                string current = GetSafeName(param.Name);
                if (string.IsNullOrEmpty(current))
                    continue;
                if (current.StartsWith("<", StringComparison.Ordinal))
                    continue;

                string newName = GenerateUniqueIdentifier(used);
                param.Name = newName;
                if (param.ParamDef != null)
                    param.ParamDef.Name = newName;
                used.Add(newName);
            }

            foreach (var paramDef in method.ParamDefs)
            {
                if (paramDef == null)
                    continue;
                string current = GetSafeName(paramDef.Name);
                if (string.IsNullOrEmpty(current) || current.StartsWith("<", StringComparison.Ordinal))
                    continue;
                if (!used.Contains(current))
                {
                    string newName = GenerateUniqueIdentifier(used);
                    paramDef.Name = newName;
                    used.Add(newName);
                }
            }
        }

        private static void RenameLocals(MethodDef method)
        {
            var body = method.Body;
            if (body == null || !body.HasVariables)
                return;

            foreach (var local in body.Variables)
            {
                if (local == null)
                    continue;
                string current = GetSafeName(local.Name);
                if (!string.IsNullOrEmpty(current) && !current.StartsWith("V_", StringComparison.Ordinal))
                    continue;

                local.Name = GenerateIdentifier(Randomizer.Next(6, 12));
            }
        }

        private static string GetSafeName(string value)
        {
            return string.IsNullOrEmpty(value) ? string.Empty : value;
        }

        private static string GenerateUniqueIdentifier(HashSet<string> used)
        {
            string candidate;
            do
            {
                candidate = GenerateIdentifier(Randomizer.Next(6, 12));
            } while (used.Contains(candidate));
            return candidate;
        }

        private static string GenerateIdentifier(int length)
        {
            var buffer = new char[length];
            for (int i = 0; i < length; i++)
                buffer[i] = IdentifierChars[Randomizer.Next(IdentifierChars.Length)];
            return new string(buffer);
        }
    }
}

