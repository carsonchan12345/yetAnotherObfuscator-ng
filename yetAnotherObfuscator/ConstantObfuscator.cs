using System;
using System.Collections.Generic;
using dnlib.DotNet;
using dnlib.DotNet.Emit;

namespace yetAnotherObfuscator
{
    public static class ConstantObfuscator
    {
        private static readonly Random Randomizer = new Random();

        public static void Apply(ModuleDef module)
        {
            if (module == null)
                return;

            foreach (var type in module.GetTypes())
            {
                if (type == null || type.IsGlobalModuleType || !type.HasMethods)
                    continue;

                foreach (var method in type.Methods)
                {
                    if (!method.HasBody)
                        continue;
                    if (method.Body.ExceptionHandlers != null && method.Body.ExceptionHandlers.Count > 0)
                        continue;

                    ObfuscateMethod(method);
                }
            }
        }

        private static void ObfuscateMethod(MethodDef method)
        {
            var body = method.Body;
            var instrs = body.Instructions;
            bool modified = false;
            var processed = new HashSet<Instruction>();

            for (int i = 0; i < instrs.Count; i++)
            {
                var instr = instrs[i];
                if (processed.Contains(instr))
                    continue;
                if (!IsSupportedConstant(instr))
                    continue;

                int original = instr.GetLdcI4Value();
                int mask = GenerateMask();
                instr.OpCode = OpCodes.Ldc_I4;
                instr.Operand = original ^ mask;
                var pushMask = Instruction.Create(OpCodes.Ldc_I4, mask);
                instrs.Insert(++i, pushMask);

                var xorInstr = Instruction.Create(OpCodes.Xor);
                instrs.Insert(++i, xorInstr);
                processed.Add(instr);
                processed.Add(pushMask);
                processed.Add(xorInstr);
                modified = true;
            }

            if (modified && body.MaxStack < 2)
                body.MaxStack = 2;
        }

        private static bool IsSupportedConstant(Instruction instruction)
        {
            if (instruction.OpCode == OpCodes.Ldc_I4 || instruction.OpCode == OpCodes.Ldc_I4_S)
                return true;

            if (instruction.OpCode == OpCodes.Ldc_I4_0 || instruction.OpCode == OpCodes.Ldc_I4_1 ||
                instruction.OpCode == OpCodes.Ldc_I4_2 || instruction.OpCode == OpCodes.Ldc_I4_3 ||
                instruction.OpCode == OpCodes.Ldc_I4_4 || instruction.OpCode == OpCodes.Ldc_I4_5 ||
                instruction.OpCode == OpCodes.Ldc_I4_6 || instruction.OpCode == OpCodes.Ldc_I4_7 ||
                instruction.OpCode == OpCodes.Ldc_I4_8 || instruction.OpCode == OpCodes.Ldc_I4_M1)
                return true;

            return false;
        }

        private static int GenerateMask()
        {
            int mask;
            do
            {
                mask = Randomizer.Next(int.MinValue, int.MaxValue);
            } while (mask == 0);
            return mask;
        }
    }
}
