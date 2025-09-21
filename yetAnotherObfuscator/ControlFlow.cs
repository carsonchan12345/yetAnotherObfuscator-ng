using dnlib.DotNet;
using dnlib.DotNet.Emit;
using System;
using System.Collections.Generic;
using System.Linq;

namespace yetAnotherObfuscator
{
    class ControlFlow
    {
        // TODO: Reintroduce trampoline and flatten passes once stability issues are resolved.
        public class ControlFlowOptions
        {
            public bool UseOpaquePredicates { get; set; }
            public bool UseBlockSplitting { get; set; }
            public bool UseBranchRewrite { get; set; }
            public bool UseExceptionDispatcher { get; set; }

            public bool HasAny =>
                UseOpaquePredicates || UseBlockSplitting || UseBranchRewrite || UseExceptionDispatcher;
        }

        private static readonly Random Randomizer = new Random();
        private static readonly char[] IdentifierChars = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ1234567890".ToCharArray();
        private const int MaxInstructionBudget = 400;
        private const int BranchRewriteLimit = 64;
        private const int BlockSplitIterationLimit = 56;

        public static void Apply(ModuleDef moduleDef, ControlFlowOptions options)
        {
            if (options == null || !options.HasAny)
                return;

            Console.WriteLine("[+] Applying control-flow obfuscation (" + Describe(options) + ")");
            var types = moduleDef.GetTypes().ToList();
            int totalMethods = types.Sum(t => t.Methods.Count);
            int processed = 0;

            foreach (var type in types)
            {
                if (!IsTypeEligible(type))
                    continue;

                foreach (var method in type.Methods.ToList())
                {
                    try
                    {
                        ProcessMethod(moduleDef, type, method, options);
                    }
                    catch
                    {
                        // Skip methods that cannot be transformed; keep best-effort semantics
                    }
                    finally
                    {
                        processed++;
                        if (processed % 100 == 0)
                            Console.WriteLine($"    -> control-flow processed {processed}/{totalMethods} methods");
                    }
                }
            }
        }

        private static void ProcessMethod(ModuleDef module, TypeDef type, MethodDef method, ControlFlowOptions options)
        {
            if (!IsMethodEligible(method))
                return;

            var target = method;

            if (!IsMethodEligible(target))
                return;

            var body = target.Body;
            if (body == null || !body.HasInstructions)
                return;

            bool heavy = body.Instructions.Count > MaxInstructionBudget;

            if (options.UseOpaquePredicates)
                ApplyOpaquePredicates(target);

            if (options.UseBlockSplitting)
                InjectBlockSplitting(target, heavy);

            if (options.UseBranchRewrite)
                RewriteBranchConditions(target, heavy);

            if (options.UseExceptionDispatcher && !heavy)
                AddExceptionDispatcher(module, target);

            body.KeepOldMaxStack = false;
            body.UpdateInstructionOffsets();
            body.SimplifyBranches();
            body.OptimizeBranches();
        }

        private static bool IsTypeEligible(TypeDef type)
        {
            if (type == null)
                return false;
            if (dnlib.DotNet.UTF8String.IsNullOrEmpty(type.Name))
                return false;
            if (type.Name.String.StartsWith("<"))
                return false;
            return true;
        }

        private static bool IsMethodEligible(MethodDef method)
        {
            if (method == null)
                return false;
            if (method.Name == "0xb12a2")
                return false;
            if (!method.HasBody || method.Body == null || !method.Body.HasInstructions)
                return false;
            if (method.IsConstructor || method.IsStaticConstructor)
                return false;
            if (method.IsAbstract || method.IsPinvokeImpl)
                return false;
            if (method.Body.ExceptionHandlers != null && method.Body.ExceptionHandlers.Count > 0)
                return false;
            if (method.HasGenericParameters)
                return false;
            if (method.DeclaringType != null && method.DeclaringType.HasGenericParameters)
                return false;
            return true;
        }

        private static void ApplyOpaquePredicates(MethodDef method)
        {
            var body = method.Body;
            if (body == null || !body.HasInstructions)
                return;

            var instrs = body.Instructions;
            if (instrs.Count == 0)
                return;

            var first = instrs[0];
            var junkStart = Instruction.Create(OpCodes.Nop);
            var junkStr = GetRandomString(Randomizer.Next(12, 20));
            var junkLoad = Instruction.Create(OpCodes.Ldstr, junkStr);
            var junkPop = Instruction.Create(OpCodes.Pop);
            var junkReturn = Instruction.Create(OpCodes.Br_S, first);

            int variant = Randomizer.Next(3);
            switch (variant)
            {
                case 0:
                {
                    var ldc1a = Instruction.Create(OpCodes.Ldc_I4_1);
                    var ldc1b = Instruction.Create(OpCodes.Ldc_I4_1);
                    var ceq = Instruction.Create(OpCodes.Ceq);
                    var brTrue = Instruction.Create(OpCodes.Brtrue_S, first);
                    var brJunk = Instruction.Create(OpCodes.Br_S, junkStart);

                    instrs.Insert(0, brJunk);
                    instrs.Insert(0, brTrue);
                    instrs.Insert(0, ceq);
                    instrs.Insert(0, ldc1b);
                    instrs.Insert(0, ldc1a);
                    break;
                }
                case 1:
                {
                    int value = Randomizer.Next(1000, 4000);
                    var ldcA = Instruction.Create(OpCodes.Ldc_I4, value);
                    var ldcB = Instruction.Create(OpCodes.Ldc_I4, value);
                    var sub = Instruction.Create(OpCodes.Sub);
                    var brFalse = Instruction.Create(OpCodes.Brfalse_S, first);
                    var brJunk = Instruction.Create(OpCodes.Br_S, junkStart);

                    instrs.Insert(0, brJunk);
                    instrs.Insert(0, brFalse);
                    instrs.Insert(0, sub);
                    instrs.Insert(0, ldcB);
                    instrs.Insert(0, ldcA);
                    break;
                }
                default:
                {
                    int a = Randomizer.Next(5, 15);
                    int b = Randomizer.Next(3, 9);
                    int product = a * b;
                    var ldcA = Instruction.Create(OpCodes.Ldc_I4, a);
                    var ldcB = Instruction.Create(OpCodes.Ldc_I4, b);
                    var mul1 = Instruction.Create(OpCodes.Mul);
                    var ldcC = Instruction.Create(OpCodes.Ldc_I4, product);
                    var ldcD = Instruction.Create(OpCodes.Ldc_I4, 1);
                    var mul2 = Instruction.Create(OpCodes.Mul);
                    var sub = Instruction.Create(OpCodes.Sub);
                    var brTrue = Instruction.Create(OpCodes.Brtrue_S, first);
                    var brJunk = Instruction.Create(OpCodes.Br_S, junkStart);

                    instrs.Insert(0, brJunk);
                    instrs.Insert(0, brTrue);
                    instrs.Insert(0, sub);
                    instrs.Insert(0, mul2);
                    instrs.Insert(0, ldcD);
                    instrs.Insert(0, ldcC);
                    instrs.Insert(0, mul1);
                    instrs.Insert(0, ldcB);
                    instrs.Insert(0, ldcA);
                    break;
                }
            }

            int insertIndex = Math.Min(instrs.Count, variant == 0 ? 5 : variant == 1 ? 5 : 9);
            instrs.Insert(insertIndex++, junkStart);
            instrs.Insert(insertIndex++, junkLoad);
            instrs.Insert(insertIndex++, junkPop);
            instrs.Insert(insertIndex++, junkReturn);

            if (body.MaxStack < 4)
                body.MaxStack = 4;
        }

        private static void InjectBlockSplitting(MethodDef method, bool budgeted)
        {
            var body = method.Body;
            if (body == null || !body.HasInstructions)
                return;

            var instrs = body.Instructions;
            if (instrs.Count < 8)
                return;

            int index = Math.Min(instrs.Count - 1, 8);
            int iterations = 0;
            while (index < instrs.Count - 1)
            {
                if (budgeted && iterations++ > BlockSplitIterationLimit)
                    break;

                var current = instrs[index];
                if (current.OpCode.FlowControl != FlowControl.Next || current.OpCode == OpCodes.Nop)
                {
                    index++;
                    continue;
                }

                var junkStart = Instruction.Create(OpCodes.Nop);
                var detour = Instruction.Create(OpCodes.Br_S, junkStart);
                var junkValue = Instruction.Create(OpCodes.Ldc_I4, Randomizer.Next(32, 2048));
                var junkPop = Instruction.Create(OpCodes.Pop);
                var brBack = Instruction.Create(OpCodes.Br_S, current);

                instrs.Insert(index, detour);
                instrs.Insert(index + 1, junkStart);
                instrs.Insert(index + 2, junkValue);
                instrs.Insert(index + 3, junkPop);
                instrs.Insert(index + 4, brBack);

                index += Randomizer.Next(5, 10);
            }

            if (body.MaxStack < 2)
                body.MaxStack = 2;
        }

        private static void RewriteBranchConditions(MethodDef method, bool budgeted)
        {
            var body = method.Body;
            if (body == null || !body.HasInstructions)
                return;

            var instrs = body.Instructions;
            int rewrites = 0;
            for (int i = 0; i < instrs.Count; i++)
            {
                var instr = instrs[i];
                if (instr.OpCode == OpCodes.Brtrue || instr.OpCode == OpCodes.Brtrue_S)
                {
                    var target = instr.Operand as Instruction;
                    if (target == null)
                        continue;

                    instrs.Insert(i, Instruction.Create(OpCodes.Ldc_I4_0));
                    instrs.Insert(i + 1, Instruction.Create(OpCodes.Ceq));
                    instrs.Insert(i + 2, Instruction.Create(OpCodes.Ldc_I4_0));
                    instrs.Insert(i + 3, Instruction.Create(OpCodes.Ceq));
                    i += 3;
                    if (body.MaxStack < 2)
                        body.MaxStack = 2;
                    rewrites++;
                    if (rewrites >= BranchRewriteLimit)
                        break;
                }
                else if (instr.OpCode == OpCodes.Brfalse || instr.OpCode == OpCodes.Brfalse_S)
                {
                    var target = instr.Operand as Instruction;
                    if (target == null)
                        continue;

                    instrs.Insert(i, Instruction.Create(OpCodes.Ldc_I4_0));
                    instrs.Insert(i + 1, Instruction.Create(OpCodes.Ceq));
                    instrs.Insert(i + 2, Instruction.Create(OpCodes.Ldc_I4_0));
                    instrs.Insert(i + 3, Instruction.Create(OpCodes.Ceq));
                    i += 3;
                    if (body.MaxStack < 2)
                        body.MaxStack = 2;
                    rewrites++;
                    if (rewrites >= BranchRewriteLimit)
                        break;
                }
            }
        }

        public static string Describe(ControlFlowOptions options)
        {
            if (options == null)
                return "none";

            var parts = new List<string>();
            if (options.UseOpaquePredicates) parts.Add("opaque");
            if (options.UseBlockSplitting) parts.Add("split");
            if (options.UseBranchRewrite) parts.Add("branch");
            if (options.UseExceptionDispatcher) parts.Add("exception");

            return parts.Count == 0 ? "none" : string.Join(",", parts);
        }

        private static void AddExceptionDispatcher(ModuleDef module, MethodDef method)
        {
            var body = method.Body;
            if (body == null || !body.HasInstructions)
                return;
            if (body.ExceptionHandlers.Count > 0)
                return;

            var originalFirst = body.Instructions[0];
            var tryStart = Instruction.Create(OpCodes.Nop);
            var enterTry = Instruction.Create(OpCodes.Leave_S, originalFirst);
            var handlerStart = Instruction.Create(OpCodes.Pop);
            var handlerLeave = Instruction.Create(OpCodes.Leave_S, originalFirst);
            var handlerEnd = Instruction.Create(OpCodes.Nop);

            // insert reversed so final order is tryStart, enterTry, handlerStart, handlerLeave, handlerEnd, original...
            body.Instructions.Insert(0, handlerEnd);
            body.Instructions.Insert(0, handlerLeave);
            body.Instructions.Insert(0, handlerStart);
            body.Instructions.Insert(0, enterTry);
            body.Instructions.Insert(0, tryStart);

            body.ExceptionHandlers.Add(new ExceptionHandler(ExceptionHandlerType.Catch)
            {
                CatchType = module.Import(typeof(Exception)),
                TryStart = tryStart,
                TryEnd = handlerStart,
                HandlerStart = handlerStart,
                HandlerEnd = handlerEnd
            });

            if (body.MaxStack < 4)
                body.MaxStack = 4;
        }

        private static string GetRandomString(int length)
        {
            var buffer = new char[length];
            for (int i = 0; i < length; i++)
                buffer[i] = IdentifierChars[Randomizer.Next(IdentifierChars.Length)];
            return new string(buffer);
        }
    }
}
