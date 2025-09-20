using System;
using System.Collections.Generic;
using System.Reflection;

namespace yetAnotherObfuscator
{
    internal enum VmOp : byte
    {
        Nop = 0,
        LdArg = 1,
        LdArgThis = 2,
        LdLoc = 3,
        StLoc = 4,
        Ldc_I4 = 5,
        LdNull = 6,
            Add = 10,
            Sub = 11,
            Mul = 12,
            Div = 13,
            Rem = 14,
            And = 15,
            Or = 16,
            Xor = 17,
            Call = 20,
            Br = 30,
            BrTrue = 31,
            BrFalse = 32,
            Ret = 40
    }

    public static class VirtualizationInterpreter
    {
        public static object Execute(MethodBase method, byte[] code, object instance, object[] args, int localCount)
        {
            if (method == null)
                throw new ArgumentNullException(nameof(method));
            if (code == null)
                throw new ArgumentNullException(nameof(code));

            var stack = new Stack<object>();
            var locals = localCount > 0 ? new object[localCount] : Array.Empty<object>();

            int pc = 0;
            while (pc < code.Length)
            {
                VmOp op = (VmOp)code[pc++];
                switch (op)
                {
                    case VmOp.Nop:
                        break;
                    case VmOp.LdArg:
                    {
                        byte index = code[pc++];
                        stack.Push(index < args.Length ? args[index] : null);
                        break;
                    }
                    case VmOp.LdArgThis:
                        stack.Push(instance);
                        break;
                    case VmOp.LdLoc:
                    {
                        byte index = code[pc++];
                        stack.Push(index < locals.Length ? locals[index] : null);
                        break;
                    }
                    case VmOp.StLoc:
                    {
                        byte index = code[pc++];
                        locals[index] = stack.Pop();
                        break;
                    }
                    case VmOp.Ldc_I4:
                    {
                        int value = BitConverter.ToInt32(code, pc);
                        pc += 4;
                        stack.Push(value);
                        break;
                    }
                    case VmOp.LdNull:
                        stack.Push(null);
                        break;
                    case VmOp.Add:
                        stack.Push(AsInt(stack.Pop()) + AsInt(stack.Pop()));
                        break;
                    case VmOp.Sub:
                    {
                        int rhs = AsInt(stack.Pop());
                        int lhs = AsInt(stack.Pop());
                        stack.Push(lhs - rhs);
                        break;
                    }
                    case VmOp.Mul:
                        stack.Push(AsInt(stack.Pop()) * AsInt(stack.Pop()));
                        break;
                    case VmOp.Div:
                    {
                        int rhs = AsInt(stack.Pop());
                        int lhs = AsInt(stack.Pop());
                        stack.Push(lhs / rhs);
                        break;
                    }
                    case VmOp.Rem:
                    {
                        int rhs = AsInt(stack.Pop());
                        int lhs = AsInt(stack.Pop());
                        stack.Push(lhs % rhs);
                        break;
                    }
                    case VmOp.And:
                        stack.Push(AsInt(stack.Pop()) & AsInt(stack.Pop()));
                        break;
                    case VmOp.Or:
                        stack.Push(AsInt(stack.Pop()) | AsInt(stack.Pop()));
                        break;
                    case VmOp.Xor:
                        stack.Push(AsInt(stack.Pop()) ^ AsInt(stack.Pop()));
                        break;
                    case VmOp.Call:
                    {
                        byte callKind = code[pc++];
                        int token = BitConverter.ToInt32(code, pc);
                        pc += 4;
                        var target = method.Module.ResolveMethod(token);
                        var parameters = target.GetParameters();
                        object[] callArgs = parameters.Length == 0 ? Array.Empty<object>() : new object[parameters.Length];
                        for (int i = parameters.Length - 1; i >= 0; i--)
                        {
                            object value = stack.Pop();
                            callArgs[i] = EnsureType(value, parameters[i].ParameterType);
                        }

                        object targetInstance = null;
                        if (callKind != 0)
                        {
                            targetInstance = stack.Pop();
                        }

                        object result;
                        if (target is MethodInfo methodInfo)
                        {
                            result = methodInfo.Invoke(targetInstance, callArgs);
                            if (methodInfo.ReturnType != typeof(void))
                                stack.Push(result);
                        }
                        else if (target is ConstructorInfo ctor)
                        {
                            result = ctor.Invoke(callArgs);
                            stack.Push(result);
                        }
                        else
                        {
                            throw new NotSupportedException($"Unsupported call target: {target}");
                        }
                        break;
                    }
                    case VmOp.Br:
                    {
                        int offset = BitConverter.ToInt32(code, pc);
                        pc = offset;
                        break;
                    }
                    case VmOp.BrTrue:
                    {
                        int offset = BitConverter.ToInt32(code, pc);
                        pc += 4;
                        bool condition = ToBoolean(stack.Pop());
                        if (condition)
                            pc = offset;
                        break;
                    }
                    case VmOp.BrFalse:
                    {
                        int offset = BitConverter.ToInt32(code, pc);
                        pc += 4;
                        bool condition = ToBoolean(stack.Pop());
                        if (!condition)
                            pc = offset;
                        break;
                    }
                    case VmOp.Ret:
                        return stack.Count > 0 ? stack.Pop() : null;
                    default:
                        throw new NotSupportedException($"Unsupported VM opcode: {op}");
                }
            }
            return null;
        }

        public static byte[] Decode(byte[] data, byte key)
        {
            if (data == null)
                return null;
            for (int i = 0; i < data.Length; i++)
                data[i] = (byte)(data[i] ^ key);
            return data;
        }

        private static int AsInt(object value)
        {
            if (value is int i)
                return i;
            if (value is short s)
                return s;
            if (value is byte b)
                return b;
            if (value is sbyte sb)
                return sb;
            if (value is long l)
                return (int)l;
            if (value is uint ui)
                return (int)ui;
            if (value is ushort us)
                return us;
            if (value is char ch)
                return ch;
            if (value == null)
                return 0;
            return Convert.ToInt32(value);
        }

        private static bool ToBoolean(object value)
        {
            if (value is bool b)
                return b;
            if (value is int i)
                return i != 0;
            if (value is null)
                return false;
            return Convert.ToBoolean(value);
        }

        private static object EnsureType(object value, Type targetType)
        {
            if (targetType == typeof(object) || targetType == typeof(void))
                return value;
            if (value == null)
                return null;
            if (targetType.IsInstanceOfType(value))
                return value;
            if (targetType.IsEnum)
                return Enum.ToObject(targetType, AsInt(value));
            if (targetType.IsValueType)
                return Convert.ChangeType(value, targetType);
            return value;
        }
    }
}
