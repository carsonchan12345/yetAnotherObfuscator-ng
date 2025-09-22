using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using dnlib.DotNet;
using dnlib.DotNet.Emit;

namespace yetAnotherObfuscator
{
    public static class VirtualizationObfuscator
    {
        private static readonly Random Randomizer = new Random();

        public static void Apply(ModuleDef module)
        {
            if (module == null)
                return;

            var interpreterType = InjectInterpreter(module);
            var executeMethod = interpreterType.Methods.First(m => m.Name == nameof(VirtualizationInterpreter.Execute));
            var decodeMethod = interpreterType.Methods.First(m => m.Name == nameof(VirtualizationInterpreter.Decode));
            var methodBaseFromHandle = module.Import(typeof(MethodBase).GetMethod("GetMethodFromHandle", new[] { typeof(RuntimeMethodHandle) }));
            var fromBase64 = module.Import(typeof(Convert).GetMethod("FromBase64String", new[] { typeof(string) }));

            foreach (var type in module.GetTypes())
            {
                if (type == null || !type.HasMethods)
                    continue;

                foreach (var method in type.Methods.ToList())
                {
                    if (!ShouldVirtualize(method))
                        continue;

                    if (!TryBuildBytecode(method, out var bytecode, out int localCount))
                        continue;

                    byte key = (byte)Randomizer.Next(1, 255);
                    InjectVirtualizedStub(module, method, bytecode, localCount, key, methodBaseFromHandle, executeMethod, decodeMethod, fromBase64);
                }
            }
        }

        private static bool ShouldVirtualize(MethodDef method)
        {
            if (method == null)
                return false;
            if (!method.HasBody || method.Body == null || !method.Body.HasInstructions)
                return false;
            if (method.IsConstructor || method.IsStaticConstructor)
                return false;
            if (method.IsAbstract || method.IsVirtual || method.IsPinvokeImpl)
                return false;
            if (method.HasGenericParameters)
                return false;
            if (method.Body.ExceptionHandlers != null && method.Body.ExceptionHandlers.Count > 0)
                return false;
            if (method.Parameters.Any(p => p.IsNormalMethodParameter && (p.Type is ByRefSig || p.Type.IsPinned)))
                return false;
            if (method.Body.Instructions.Count < 6)
                return false;
            if (method.DeclaringType != null && method.DeclaringType.Name == nameof(VirtualizationInterpreter))
                return false;
            return true;
        }

        private static bool TryBuildBytecode(MethodDef method, out byte[] bytecode, out int localCount)
        {
            var body = method.Body;
            body.SimplifyBranches();
            body.SimplifyMacros(method.Parameters);
            localCount = body.Variables.Count;

            var stream = new MemoryStream();
            var writer = new BinaryWriter(stream);
            var offsetMap = new Dictionary<Instruction, int>();
            var branches = new List<(long Position, Instruction Target)>();

            foreach (var instr in body.Instructions)
            {
                offsetMap[instr] = (int)writer.BaseStream.Position;
                switch (instr.OpCode.Code)
                {
                    case Code.Nop:
                        writer.Write((byte)VmOp.Nop);
                        break;
                    case Code.Ldarg:
                    {
                        if (!(instr.Operand is Parameter param))
                        {
                            bytecode = null;
                            return false;
                        }
                        if (param.IsHiddenThisParameter)
                        {
                            writer.Write((byte)VmOp.LdArgThis);
                        }
                        else
                        {
                            int index = param.Index;
                            if (method.HasThis)
                                index--;
                            if (index < 0 || index > byte.MaxValue)
                            {
                                bytecode = null;
                                return false;
                            }
                            writer.Write((byte)VmOp.LdArg);
                            writer.Write((byte)index);
                        }
                        break;
                    }
                    case Code.Ldloc:
                    {
                        if (!(instr.Operand is Local local))
                        {
                            bytecode = null;
                            return false;
                        }
                        if (local.Index > byte.MaxValue)
                        {
                            bytecode = null;
                            return false;
                        }
                        writer.Write((byte)VmOp.LdLoc);
                        writer.Write((byte)local.Index);
                        break;
                    }
                    case Code.Stloc:
                    {
                        if (!(instr.Operand is Local local))
                        {
                            bytecode = null;
                            return false;
                        }
                        if (local.Index > byte.MaxValue)
                        {
                            bytecode = null;
                            return false;
                        }
                        writer.Write((byte)VmOp.StLoc);
                        writer.Write((byte)local.Index);
                        break;
                    }
                    case Code.Ldc_I4:
                    {
                        int value = instr.GetLdcI4Value();
                        writer.Write((byte)VmOp.Ldc_I4);
                        writer.Write(value);
                        break;
                    }
                    case Code.Ldnull:
                        writer.Write((byte)VmOp.LdNull);
                        break;
                    case Code.Add:
                        writer.Write((byte)VmOp.Add);
                        break;
                    case Code.Sub:
                        writer.Write((byte)VmOp.Sub);
                        break;
                    case Code.Mul:
                        writer.Write((byte)VmOp.Mul);
                        break;
                    case Code.Div:
                        writer.Write((byte)VmOp.Div);
                        break;
                    case Code.Rem:
                        writer.Write((byte)VmOp.Rem);
                        break;
                    case Code.And:
                        writer.Write((byte)VmOp.And);
                        break;
                    case Code.Or:
                        writer.Write((byte)VmOp.Or);
                        break;
                    case Code.Xor:
                        writer.Write((byte)VmOp.Xor);
                        break;
                    case Code.Br:
                    case Code.Br_S:
                    {
                        writer.Write((byte)VmOp.Br);
                        long pos = writer.BaseStream.Position;
                        writer.Write(0);
                        branches.Add((pos, (Instruction)instr.Operand));
                        break;
                    }
                    case Code.Brtrue:
                    case Code.Brtrue_S:
                    {
                        writer.Write((byte)VmOp.BrTrue);
                        long pos = writer.BaseStream.Position;
                        writer.Write(0);
                        branches.Add((pos, (Instruction)instr.Operand));
                        break;
                    }
                    case Code.Brfalse:
                    case Code.Brfalse_S:
                    {
                        writer.Write((byte)VmOp.BrFalse);
                        long pos = writer.BaseStream.Position;
                        writer.Write(0);
                        branches.Add((pos, (Instruction)instr.Operand));
                        break;
                    }
                    case Code.Call:
                    case Code.Callvirt:
                    {
                        if (!(instr.Operand is IMethod targetMethod) || targetMethod is MethodSpec)
                        {
                            bytecode = null;
                            return false;
                        }
                        writer.Write((byte)VmOp.Call);
                        byte callKind = 0;
                        if (targetMethod.MethodSig.HasThis)
                            callKind = (byte)(instr.OpCode == OpCodes.Callvirt ? 2 : 1);
                        writer.Write(callKind);
                        writer.Write(targetMethod.MDToken.ToInt32());
                        break;
                    }
                    case Code.Ret:
                        writer.Write((byte)VmOp.Ret);
                        break;
                    default:
                        bytecode = null;
                        return false;
                }

                if (Randomizer.Next(0, 4) == 0)
                    writer.Write((byte)VmOp.Nop);
            }

            foreach (var (position, target) in branches)
            {
                if (!offsetMap.TryGetValue(target, out var targetOffset))
                {
                    bytecode = null;
                    return false;
                }
                writer.BaseStream.Position = position;
                writer.Write(targetOffset);
            }

            bytecode = ((MemoryStream)writer.BaseStream).ToArray();
            return true;
        }

        private static void InjectVirtualizedStub(ModuleDef module, MethodDef method, byte[] bytecode, int localCount, byte key, IMethod methodBaseFromHandle, MethodDef executeMethod, MethodDef decodeMethod, IMethod fromBase64)
        {
            var encrypted = EncryptBytecode(bytecode, key);
            var base64 = Convert.ToBase64String(encrypted);
            var body = new CilBody { InitLocals = false };
            body.ExceptionHandlers.Clear();
            method.Body = body;
            var instrs = body.Instructions;

            instrs.Add(Instruction.Create(OpCodes.Ldtoken, method));
            instrs.Add(Instruction.Create(OpCodes.Call, methodBaseFromHandle));
            instrs.Add(Instruction.Create(OpCodes.Ldstr, base64));
            instrs.Add(Instruction.Create(OpCodes.Call, fromBase64));
            EmitLoadInteger(instrs, key);
            instrs.Add(Instruction.Create(OpCodes.Call, decodeMethod));

            if (method.HasThis)
                instrs.Add(Instruction.Create(OpCodes.Ldarg_0));
            else
                instrs.Add(Instruction.Create(OpCodes.Ldnull));

            var parameters = method.Parameters.Where(p => p.IsNormalMethodParameter).ToList();
            instrs.Add(Instruction.Create(OpCodes.Ldc_I4, parameters.Count));
            instrs.Add(Instruction.Create(OpCodes.Newarr, module.CorLibTypes.Object.TypeDefOrRef));

            int paramIndex = 0;
            foreach (var param in parameters)
            {
                instrs.Add(Instruction.Create(OpCodes.Dup));
                instrs.Add(Instruction.Create(OpCodes.Ldc_I4, paramIndex++));
                instrs.Add(Instruction.Create(OpCodes.Ldarg, param));
                if (param.Type.IsValueType || param.Type.IsGenericParameter)
                {
                    var paramTypeRef = param.Type.ToTypeDefOrRef();
                    if (paramTypeRef == null)
                        return;
                    instrs.Add(Instruction.Create(OpCodes.Box, paramTypeRef));
                }
                instrs.Add(Instruction.Create(OpCodes.Stelem_Ref));
            }

            instrs.Add(Instruction.Create(OpCodes.Ldc_I4, localCount));
            instrs.Add(Instruction.Create(OpCodes.Call, executeMethod));

            var returnType = method.ReturnType;
            if (returnType.ElementType == ElementType.Void)
            {
                instrs.Add(Instruction.Create(OpCodes.Pop));
            }
            else if (returnType.IsValueType || returnType.IsGenericParameter)
            {
                var returnTypeRef = returnType.ToTypeDefOrRef();
                if (returnTypeRef == null)
                    return;
                instrs.Add(Instruction.Create(OpCodes.Unbox_Any, returnTypeRef));
            }
            else
            {
                var returnTypeRef = returnType.ToTypeDefOrRef();
                if (returnTypeRef == null)
                    return;
                instrs.Add(Instruction.Create(OpCodes.Castclass, returnTypeRef));
            }
            instrs.Add(Instruction.Create(OpCodes.Ret));
            body.MaxStack = 8;
        }

        private static TypeDef InjectInterpreter(ModuleDef module)
        {
            var existingType = module.Types.FirstOrDefault(t => t.Name == nameof(VirtualizationInterpreter));
            if (existingType != null)
                return existingType;

            var helperModule = ModuleDefMD.Load(typeof(VirtualizationInterpreter).Module);
            try
            {
                var importer = new Importer(module, ImporterOptions.TryToUseDefs);
                var map = new Dictionary<IDnlibDef, IDnlibDef>();
                var typeNameMap = new Dictionary<string, TypeDef>(StringComparer.Ordinal);
                var methodNameMap = new Dictionary<string, MethodDef>(StringComparer.Ordinal);
                var fieldNameMap = new Dictionary<string, FieldDef>(StringComparer.Ordinal);
                TypeDef interpreterClone = null;

                foreach (var helperType in helperModule.Types)
                {
                    if (!string.Equals(helperType.Namespace, "yetAnotherObfuscator", StringComparison.Ordinal))
                        continue;
                    if (helperType.Name != nameof(VirtualizationInterpreter) && helperType.Name != nameof(VmOp))
                        continue;

                    var cloned = CloneType(helperType, importer, module, null, map, typeNameMap, methodNameMap, fieldNameMap);
                    if (helperType.Name == nameof(VirtualizationInterpreter))
                        interpreterClone = cloned;
                }

                if (interpreterClone == null)
                    throw new InvalidOperationException("Failed to inject virtualization interpreter type.");

                RetargetHelperReferences(module, typeNameMap);
                return interpreterClone;
            }
            finally
            {
                helperModule.Dispose();
            }
        }

        private static TypeDef CloneType(TypeDef source, Importer importer, ModuleDef targetModule, TypeDef parent, Dictionary<IDnlibDef, IDnlibDef> map, Dictionary<string, TypeDef> typeNameMap, Dictionary<string, MethodDef> methodNameMap, Dictionary<string, FieldDef> fieldNameMap)
        {
            var baseType = source.BaseType != null ? importer.Import(source.BaseType) : targetModule.CorLibTypes.Object.TypeDefOrRef;
            var cloned = new TypeDefUser(source.Namespace, source.Name, baseType)
            {
                Attributes = source.Attributes
            };
            map[source] = cloned;
            typeNameMap[source.FullName] = cloned;

            if (parent != null)
                parent.NestedTypes.Add(cloned);
            else
                targetModule.Types.Add(cloned);

            foreach (var field in source.Fields)
            {
                var clonedField = new FieldDefUser(field.Name, importer.Import(field.FieldSig), field.Attributes)
                {
                    HasFieldRVA = field.HasFieldRVA,
                    InitialValue = field.InitialValue
                };
                cloned.Fields.Add(clonedField);
                map[field] = clonedField;
                fieldNameMap[field.FullName] = clonedField;
            }

            foreach (var nested in source.NestedTypes)
            {
                CloneType(nested, importer, targetModule, cloned, map, typeNameMap, methodNameMap, fieldNameMap);
            }

            foreach (var method in source.Methods)
            {
                var clonedMethod = new MethodDefUser(method.Name, importer.Import(method.MethodSig), method.Attributes)
                {
                    ImplAttributes = method.ImplAttributes,
                    ImplMap = method.ImplMap
                };
                map[method] = clonedMethod;
                methodNameMap[method.FullName] = clonedMethod;

                if (method.Body != null)
                {
                    var newBody = new CilBody
                    {
                        InitLocals = method.Body.InitLocals,
                        MaxStack = method.Body.MaxStack
                    };

                    var instructionMap = new Dictionary<Instruction, Instruction>();

                    foreach (var local in method.Body.Variables)
                    {
                        var typeRef = local.Type.ToTypeDefOrRef();
                        var importedType = typeRef != null ? importer.Import(typeRef).ToTypeSig() : local.Type;
                        newBody.Variables.Add(new Local(importedType));
                    }

                    foreach (var instr in method.Body.Instructions)
                    {
                        var clonedInstr = new Instruction(instr.OpCode)
                        {
                            Operand = instr.Operand,
                            SequencePoint = instr.SequencePoint
                        };
                        instructionMap[instr] = clonedInstr;
                        newBody.Instructions.Add(clonedInstr);
                    }

                    for (int i = 0; i < method.Body.Instructions.Count; i++)
                    {
                        var clonedInstr = newBody.Instructions[i];
                        switch (clonedInstr.Operand)
                        {
                            case Instruction target when instructionMap.TryGetValue(target, out var mappedTarget):
                                clonedInstr.Operand = mappedTarget;
                                break;
                            case Instruction[] targets:
                                var mappedTargets = new Instruction[targets.Length];
                                for (int j = 0; j < targets.Length; j++)
                                    mappedTargets[j] = instructionMap[targets[j]];
                                clonedInstr.Operand = mappedTargets;
                                break;
                            case MethodDef md when map.TryGetValue(md, out var mappedMethod):
                                clonedInstr.Operand = mappedMethod;
                                break;
                            case FieldDef fd when map.TryGetValue(fd, out var mappedField):
                                clonedInstr.Operand = mappedField;
                                break;
                            case TypeDef td when map.TryGetValue(td, out var mappedType):
                                clonedInstr.Operand = mappedType;
                                break;
                            case IMethod m:
                                clonedInstr.Operand = MapMethodOperand(m, map, typeNameMap, methodNameMap, importer);
                                break;
                            case IField f:
                                clonedInstr.Operand = MapFieldOperand(f, map, typeNameMap, fieldNameMap, importer);
                                break;
                            case IType t:
                                clonedInstr.Operand = MapTypeOperand(t, typeNameMap, importer);
                                break;
                        }
                    }

                    foreach (var handler in method.Body.ExceptionHandlers)
                    {
                        var clonedHandler = new ExceptionHandler(handler.HandlerType)
                        {
                            CatchType = handler.CatchType != null ? importer.Import(handler.CatchType) : null,
                            TryStart = handler.TryStart != null ? instructionMap[handler.TryStart] : null,
                            TryEnd = handler.TryEnd != null ? instructionMap[handler.TryEnd] : null,
                            HandlerStart = handler.HandlerStart != null ? instructionMap[handler.HandlerStart] : null,
                            HandlerEnd = handler.HandlerEnd != null ? instructionMap[handler.HandlerEnd] : null,
                            FilterStart = handler.FilterStart != null ? instructionMap[handler.FilterStart] : null
                        };
                        newBody.ExceptionHandlers.Add(clonedHandler);
                    }

                    newBody.SimplifyBranches();
                    clonedMethod.Body = newBody;
                }

                cloned.Methods.Add(clonedMethod);
            }

            return cloned;
        }

        private static IMethodDefOrRef MapMethodDefOrRef(IMethodDefOrRef method, Dictionary<IDnlibDef, IDnlibDef> map, Dictionary<string, TypeDef> typeNameMap, Dictionary<string, MethodDef> methodNameMap, Importer importer)
        {
            if (method == null)
                return null;

            if (methodNameMap != null && methodNameMap.TryGetValue(method.FullName, out var mappedByName))
                return mappedByName;

            if (method is MethodDef methodDef && map.TryGetValue(methodDef, out var mappedMethod) && mappedMethod is MethodDef mappedDef)
                return mappedDef;

            if (method is MemberRef memberRef)
            {
                if (typeNameMap != null && typeNameMap.TryGetValue(memberRef.DeclaringType.FullName, out var mappedType))
                {
                    var match = mappedType.Methods.FirstOrDefault(m => string.Equals(m.Name, memberRef.Name, StringComparison.Ordinal));
                    if (match != null)
                        return match;
                }

                var resolved = memberRef.Resolve();
                if (resolved is MethodDef resolvedMethod && map.TryGetValue(resolvedMethod, out var mappedResolved) && mappedResolved is MethodDef mappedResolvedMethod)
                    return mappedResolvedMethod;
            }

            return (IMethodDefOrRef)importer.Import(method);
        }
        private static IMethod MapMethodOperand(IMethod method, Dictionary<IDnlibDef, IDnlibDef> map, Dictionary<string, TypeDef> typeNameMap, Dictionary<string, MethodDef> methodNameMap, Importer importer)
        {
            if (method == null)
                return null;

            if (methodNameMap != null && methodNameMap.TryGetValue(method.FullName, out var mappedByName))
                return mappedByName;

            if (method is MethodDef methodDef && map.TryGetValue(methodDef, out var mappedMethod) && mappedMethod is MethodDef mappedDef)
                return mappedDef;

            if (method is MethodSpec methodSpec)
            {
                var methodDefOrRef = MapMethodDefOrRef(methodSpec.Method, map, typeNameMap, methodNameMap, importer);
                var sig = new GenericInstMethodSig();
                foreach (var arg in methodSpec.GenericInstMethodSig.GenericArguments)
                    sig.GenericArguments.Add(RemapTypeSig(arg, typeNameMap, importer) ?? arg);
                return new MethodSpecUser(methodDefOrRef, sig);
            }

            if (method is MemberRef memberRef)
                return MapMethodDefOrRef(memberRef, map, typeNameMap, methodNameMap, importer);

            return (IMethodDefOrRef)importer.Import(method);
        }

        private static IField MapFieldOperand(IField field, Dictionary<IDnlibDef, IDnlibDef> map, Dictionary<string, TypeDef> typeNameMap, Dictionary<string, FieldDef> fieldNameMap, Importer importer)
        {
            if (field == null)
                return null;

            if (fieldNameMap != null && fieldNameMap.TryGetValue(field.FullName, out var mappedFieldByName))
                return mappedFieldByName;

            if (field is FieldDef fieldDef && map.TryGetValue(fieldDef, out var mappedField) && mappedField is FieldDef mappedFieldDef)
                return mappedFieldDef;

            if (field is MemberRef memberRef)
            {
                if (typeNameMap != null && typeNameMap.TryGetValue(memberRef.DeclaringType.FullName, out var mappedType))
                {
                    var match = mappedType.Fields.FirstOrDefault(f => string.Equals(f.Name, memberRef.Name, StringComparison.Ordinal));
                    if (match != null)
                        return match;
                }

                var resolved = memberRef.Resolve();
                if (resolved is FieldDef resolvedField && map.TryGetValue(resolvedField, out var mappedResolved) && mappedResolved is FieldDef mappedResolvedField)
                    return mappedResolvedField;
            }

            return importer.Import(field);
        }

        private static IType MapTypeOperand(IType type, Dictionary<string, TypeDef> typeNameMap, Importer importer)
        {
            if (type == null)
                return null;

            if (type is TypeDef typeDef)
                return typeDef;

            if (typeNameMap != null && typeNameMap.TryGetValue(type.FullName, out var mappedType))
                return mappedType;

            if (type is TypeSpec typeSpec)
                return new TypeSpecUser(RemapTypeSig(typeSpec.TypeSig, typeNameMap, importer) ?? typeSpec.TypeSig);

            return importer.Import(type);
        }

        private static ITypeDefOrRef MapTypeDefOrRef(ITypeDefOrRef type, Dictionary<string, TypeDef> typeNameMap, Importer importer)
        {
            if (type == null)
                return null;

            if (type is TypeDef typeDef && typeNameMap != null && typeNameMap.TryGetValue(typeDef.FullName, out var mappedTypeDef))
                return mappedTypeDef;

            if (typeNameMap != null && typeNameMap.TryGetValue(type.FullName, out var mappedType))
                return mappedType;

            if (type is TypeSpec typeSpec)
                return new TypeSpecUser(RemapTypeSig(typeSpec.TypeSig, typeNameMap, importer) ?? typeSpec.TypeSig);

            return importer.Import(type);
        }

        private static TypeSig RemapTypeSig(TypeSig sig, Dictionary<string, TypeDef> typeNameMap, Importer importer)
        {
            if (sig == null)
                return null;

            switch (sig)
            {
                case ValueTypeSig valueTypeSig:
                    return new ValueTypeSig(MapTypeDefOrRef(valueTypeSig.TypeDefOrRef, typeNameMap, importer));
                case ClassSig classSig:
                    return new ClassSig(MapTypeDefOrRef(classSig.TypeDefOrRef, typeNameMap, importer));
                case GenericInstSig genericInstSig:
                    var genericType = RemapTypeSig(genericInstSig.GenericType, typeNameMap, importer) as ClassOrValueTypeSig ?? genericInstSig.GenericType;
                    var remappedGeneric = new GenericInstSig(genericType);
                    foreach (var argument in genericInstSig.GenericArguments)
                        remappedGeneric.GenericArguments.Add(RemapTypeSig(argument, typeNameMap, importer) ?? argument);
                    return remappedGeneric;
                case SZArraySig szArraySig:
                    return new SZArraySig(RemapTypeSig(szArraySig.Next, typeNameMap, importer) ?? szArraySig.Next);
                case ArraySig arraySig:
                    var remappedNext = RemapTypeSig(arraySig.Next, typeNameMap, importer) ?? arraySig.Next;
                    var newArray = new ArraySig(remappedNext, arraySig.Rank);
                    for (int i = 0; i < arraySig.Sizes.Count; i++)
                        newArray.Sizes.Add(arraySig.Sizes[i]);
                    for (int i = 0; i < arraySig.LowerBounds.Count; i++)
                        newArray.LowerBounds.Add(arraySig.LowerBounds[i]);
                    return newArray;
                case ByRefSig byRefSig:
                    return new ByRefSig(RemapTypeSig(byRefSig.Next, typeNameMap, importer) ?? byRefSig.Next);
                case PtrSig PtrSig:
                    return new PtrSig(RemapTypeSig(PtrSig.Next, typeNameMap, importer) ?? PtrSig.Next);
                default:
                    return sig;
            }
        }

        private static void RetargetHelperReferences(ModuleDef module, Dictionary<string, TypeDef> typeNameMap)
        {
            if (typeNameMap == null || typeNameMap.Count == 0)
                return;

            var helperNames = new HashSet<string>(typeNameMap.Keys, StringComparer.Ordinal);
            foreach (var typeRef in module.GetTypeRefs())
            {
                if (!helperNames.Contains(typeRef.FullName))
                    continue;

                typeRef.ResolutionScope = module;
            }
        }
        private static byte[] EncryptBytecode(byte[] bytecode, byte key)
        {
            var result = new byte[bytecode.Length];
            for (int i = 0; i < bytecode.Length; i++)
                result[i] = (byte)(bytecode[i] ^ key);
            return result;
        }

        private static void EmitLoadInteger(IList<Instruction> instrs, int value)
        {
            if (value >= sbyte.MinValue && value <= sbyte.MaxValue)
                instrs.Add(Instruction.Create(OpCodes.Ldc_I4_S, (sbyte)value));
            else
                instrs.Add(Instruction.Create(OpCodes.Ldc_I4, value));
        }
    }
}
