using System;
using System.Collections.Generic;
using System.Linq;
using dnlib.DotNet;
using dnlib.DotNet.Emit;

namespace yetAnotherObfuscator
{
    public static class ResourceObfuscator
    {
        private static readonly Random Randomizer = new Random();

        public static void Apply(ModuleDef module)
        {
            if (module == null)
                return;

            var embeddedResources = module.Resources?.OfType<EmbeddedResource>().ToList();
            if (embeddedResources == null || embeddedResources.Count == 0)
                return;

            byte xorKey = (byte)Randomizer.Next(1, 255);
            bool anyEncrypted = false;
            var nameMap = new System.Collections.Generic.Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var resource in embeddedResources)
            {
                if (!ShouldEncryptResource(resource))
                    continue;

                var reader = resource.CreateReader();
                var data = reader.ReadBytes((int)reader.Length);
                for (int i = 0; i < data.Length; i++)
                    data[i] = (byte)(data[i] ^ xorKey);

                string newName = RenameResource(resource.Name, nameMap);
                var encrypted = new EmbeddedResource(newName, data, resource.Attributes);
                int index = module.Resources.IndexOf(resource);
                module.Resources[index] = encrypted;
                anyEncrypted = true;
            }

            if (!anyEncrypted)
                return;

            var helperMethod = InjectHelperMethod(module);
            RewriteResourceAccess(module, helperMethod, xorKey, nameMap);
        }

        private static bool ShouldEncryptResource(EmbeddedResource resource)
        {
            if (resource == null)
                return false;
            if (string.IsNullOrEmpty(resource.Name))
                return false;
            if (resource.Name.StartsWith("System", StringComparison.Ordinal) ||
                resource.Name.StartsWith("Microsoft", StringComparison.Ordinal))
                return false;
            if (resource.ResourceType == ResourceType.AssemblyLinked)
                return false;
            return true;
        }

        private static string RenameResource(string originalName, System.Collections.Generic.Dictionary<string, string> map)
        {
            if (map.TryGetValue(originalName, out var existing))
                return existing;

            string suffix = string.Empty;
            int lastDot = originalName.LastIndexOf('.');
            if (lastDot >= 0)
                suffix = originalName.Substring(lastDot);

            string newName;
            do
            {
                newName = GenerateIdentifier(12) + suffix;
            } while (map.ContainsValue(newName));

            map[originalName] = newName;
            return newName;
        }

        private static MethodDef InjectHelperMethod(ModuleDef module)
        {
            foreach (var method in module.GlobalType.Methods)
            {
                if (method.Name == "DecryptResourceStream")
                    return method;
            }

            var streamType = module.Import(typeof(System.IO.Stream));
            var memoryStreamType = module.Import(typeof(System.IO.MemoryStream));
            var streamTypeSig = streamType.ToTypeSig();
            var methodSig = MethodSig.CreateStatic(streamTypeSig, streamTypeSig, module.CorLibTypes.Byte);
            var helperMethod = new MethodDefUser("DecryptResourceStream", methodSig,
                MethodAttributes.Public | MethodAttributes.Static | MethodAttributes.HideBySig);

            var body = new CilBody { InitLocals = true };
            helperMethod.Body = body;
            body.MaxStack = 3;

            var memoryStreamSig = memoryStreamType.ToTypeSig();
            body.Variables.Add(new Local(memoryStreamSig));
            body.Variables.Add(new Local(module.CorLibTypes.Int32));

            var ctorMemoryStream = module.Import(typeof(System.IO.MemoryStream).GetConstructor(Type.EmptyTypes));
            var readByte = module.Import(typeof(System.IO.Stream).GetMethod("ReadByte", Type.EmptyTypes));
            var writeByte = module.Import(typeof(System.IO.MemoryStream).GetMethod("WriteByte", new[] { typeof(byte) }));
            var closeStream = module.Import(typeof(System.IO.Stream).GetMethod("Close", Type.EmptyTypes));
            var setPosition = module.Import(typeof(System.IO.MemoryStream).GetProperty("Position").GetSetMethod());

            var ret = Instruction.Create(OpCodes.Ret);
            var loopStart = Instruction.Create(OpCodes.Nop);
            var exitLoop = Instruction.Create(OpCodes.Nop);

            var instrs = body.Instructions;
            instrs.Add(Instruction.Create(OpCodes.Ldarg_0));
            instrs.Add(Instruction.Create(OpCodes.Brtrue_S, loopStart));
            instrs.Add(Instruction.Create(OpCodes.Ldnull));
            instrs.Add(ret);

            instrs.Add(loopStart);
            instrs.Add(Instruction.Create(OpCodes.Newobj, ctorMemoryStream));
            instrs.Add(Instruction.Create(OpCodes.Stloc_0));

            var readLoop = Instruction.Create(OpCodes.Nop);
            instrs.Add(readLoop);
            instrs.Add(Instruction.Create(OpCodes.Ldarg_0));
            instrs.Add(Instruction.Create(OpCodes.Callvirt, readByte));
            instrs.Add(Instruction.Create(OpCodes.Stloc_1));
            instrs.Add(Instruction.Create(OpCodes.Ldloc_1));
            instrs.Add(Instruction.Create(OpCodes.Ldc_I4_M1));
            instrs.Add(Instruction.Create(OpCodes.Ceq));
            instrs.Add(Instruction.Create(OpCodes.Brtrue_S, exitLoop));

            instrs.Add(Instruction.Create(OpCodes.Ldloc_0));
            instrs.Add(Instruction.Create(OpCodes.Ldloc_1));
            instrs.Add(Instruction.Create(OpCodes.Ldarg_1));
            instrs.Add(Instruction.Create(OpCodes.Xor));
            instrs.Add(Instruction.Create(OpCodes.Conv_U1));
            instrs.Add(Instruction.Create(OpCodes.Callvirt, writeByte));
            instrs.Add(Instruction.Create(OpCodes.Br_S, readLoop));

            instrs.Add(exitLoop);
            instrs.Add(Instruction.Create(OpCodes.Ldarg_0));
            instrs.Add(Instruction.Create(OpCodes.Callvirt, closeStream));
            instrs.Add(Instruction.Create(OpCodes.Ldloc_0));
            instrs.Add(Instruction.Create(OpCodes.Ldc_I4_0));
            instrs.Add(Instruction.Create(OpCodes.Conv_I8));
            instrs.Add(Instruction.Create(OpCodes.Callvirt, setPosition));
            instrs.Add(Instruction.Create(OpCodes.Ldloc_0));
            instrs.Add(ret);

            module.GlobalType.Methods.Add(helperMethod);
            return helperMethod;
        }

        private static void RewriteResourceAccess(ModuleDef module, MethodDef helper, byte key, System.Collections.Generic.Dictionary<string, string> nameMap)
        {
            foreach (var type in module.GetTypes())
            {
                if (!type.HasMethods)
                    continue;

                foreach (var method in type.Methods)
                {
                    if (!method.HasBody)
                        continue;

                    var instrs = method.Body.Instructions;
                    bool modified = false;

                    for (int i = 0; i < instrs.Count; i++)
                    {
                        var instr = instrs[i];
                        if (instr.OpCode == OpCodes.Callvirt && instr.Operand is IMethod called)
                        {
                            if (called.Name == "GetManifestResourceStream" &&
                                called.DeclaringType.FullName == "System.Reflection.Assembly" &&
                                called.MethodSig.Params.Count == 1)
                            {
                                if (i + 2 < instrs.Count && instrs[i + 1].OpCode == OpCodes.Ldc_I4_S &&
                                    instrs[i + 2].OpCode == OpCodes.Call && instrs[i + 2].Operand == helper)
                                    continue;

                                if (i > 0 && instrs[i - 1].OpCode == OpCodes.Ldstr)
                                {
                                    string name = instrs[i - 1].Operand as string;
                                    if (!string.IsNullOrEmpty(name) && nameMap.TryGetValue(name, out var newName))
                                        instrs[i - 1].Operand = newName;
                                }

                                instrs.Insert(++i, Instruction.Create(OpCodes.Ldc_I4_S, (sbyte)key));
                                instrs.Insert(++i, Instruction.Create(OpCodes.Call, helper));
                                modified = true;
                            }
                        }
                    }

                    if (modified)
                    {
                        method.Body.SimplifyBranches();
                        method.Body.OptimizeBranches();
                        if (method.Body.MaxStack < 3)
                            method.Body.MaxStack = 3;
                    }
                }
            }
        }

        private static string GenerateIdentifier(int length)
        {
            var chars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789";
            var buffer = new char[length];
            for (int i = 0; i < length; i++)
                buffer[i] = chars[Randomizer.Next(chars.Length)];
            return new string(buffer);
        }
    }
}
