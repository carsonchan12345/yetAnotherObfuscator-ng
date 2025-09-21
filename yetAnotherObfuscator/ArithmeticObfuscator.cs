using System.Collections.Generic;
using dnlib.DotNet;
using dnlib.DotNet.Emit;

namespace yetAnotherObfuscator
{
    public static class ArithmeticObfuscator
    {
        private static readonly HashSet<Code> SafeLoadCodes = new HashSet<Code>
        {
            Code.Ldc_I4, Code.Ldc_I4_S, Code.Ldc_I4_0, Code.Ldc_I4_1, Code.Ldc_I4_2,
            Code.Ldc_I4_3, Code.Ldc_I4_4, Code.Ldc_I4_5, Code.Ldc_I4_6, Code.Ldc_I4_7,
            Code.Ldc_I4_8, Code.Ldc_I4_M1,
            Code.Ldarg, Code.Ldarg_S, Code.Ldarg_0, Code.Ldarg_1, Code.Ldarg_2, Code.Ldarg_3,
            Code.Ldloc, Code.Ldloc_S, Code.Ldloc_0, Code.Ldloc_1, Code.Ldloc_2, Code.Ldloc_3
        };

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
                    if (!ShouldProcess(method))
                        continue;

                    ObfuscateMethod(method);
                }
            }
        }

        private static bool ShouldProcess(MethodDef method)
        {
            if (method == null)
                return false;
            if (!method.HasBody || method.Body == null || !method.Body.HasInstructions)
                return false;
            if (method.Body.ExceptionHandlers != null && method.Body.ExceptionHandlers.Count > 0)
                return false;
            return true;
        }

        private static void ObfuscateMethod(MethodDef method)
        {
            var instrs = method.Body.Instructions;
            bool modified = false;

            for (int i = 0; i < instrs.Count; i++)
            {
                var instr = instrs[i];
                switch (instr.OpCode.Code)
                {
                    case Code.Add:
                        if (IsSafeArithmeticContext(instrs, i))
                        {
                            var negInstr = Instruction.Create(OpCodes.Neg);
                            instrs.Insert(i, negInstr);
                            i++;
                            instr.OpCode = OpCodes.Sub;
                            modified = true;
                        }
                        break;
                    case Code.Sub:
                        if (IsSafeArithmeticContext(instrs, i))
                        {
                            var negInstr = Instruction.Create(OpCodes.Neg);
                            instrs.Insert(i, negInstr);
                            i++;
                            instr.OpCode = OpCodes.Add;
                            modified = true;
                        }
                        break;
                }
            }

            if (modified)
            {
                method.Body.SimplifyBranches();
                method.Body.OptimizeBranches();
                if (method.Body.MaxStack < 2)
                    method.Body.MaxStack = 2;
            }
        }

        private static bool IsSafeArithmeticContext(IList<Instruction> instrs, int index)
        {
            if (index < 2)
                return false;

            return IsSafeOperandInstruction(instrs[index - 1]) && IsSafeOperandInstruction(instrs[index - 2]);
        }

        private static bool IsSafeOperandInstruction(Instruction instruction)
        {
            if (instruction == null)
                return false;

            if (SafeLoadCodes.Contains(instruction.OpCode.Code))
                return true;

            return false;
        }
    }
}
