using System.Collections.Generic;
using dnlib.DotNet;
using dnlib.DotNet.Emit;

namespace yetAnotherObfuscator
{
    public static class ExceptionObfuscator
    {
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

                    InjectFakeHandler(method);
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
            if (method.IsAbstract || method.IsConstructor || method.IsStaticConstructor)
                return false;
            return true;
        }

        private static void InjectFakeHandler(MethodDef method)
        {
            var body = method.Body;
            var originalInstructions = new List<Instruction>(body.Instructions);
            body.Instructions.Clear();

            var tryStart = Instruction.Create(OpCodes.Nop);
            var leaveTarget = Instruction.Create(OpCodes.Nop);
            var finallyStart = Instruction.Create(OpCodes.Nop);

            body.Instructions.Add(tryStart);
            body.Instructions.Add(Instruction.Create(OpCodes.Leave_S, leaveTarget));
            body.Instructions.Add(finallyStart);
            body.Instructions.Add(Instruction.Create(OpCodes.Ldc_I4_0));
            body.Instructions.Add(Instruction.Create(OpCodes.Pop));
            body.Instructions.Add(Instruction.Create(OpCodes.Endfinally));
            body.Instructions.Add(leaveTarget);

            foreach (var instr in originalInstructions)
                body.Instructions.Add(instr);

            body.ExceptionHandlers.Add(new ExceptionHandler(ExceptionHandlerType.Finally)
            {
                TryStart = tryStart,
                TryEnd = finallyStart,
                HandlerStart = finallyStart,
                HandlerEnd = leaveTarget
            });

            body.SimplifyBranches();
            body.OptimizeBranches();
            if (body.MaxStack < 1)
                body.MaxStack = 1;
        }
    }
}
