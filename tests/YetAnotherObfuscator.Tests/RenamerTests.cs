using System;
using System.CodeDom.Compiler;
using System.IO;
using System.Linq;
using System.Reflection;
using dnlib.DotNet;
using Microsoft.CSharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using yetAnotherObfuscator;

namespace YetAnotherObfuscator.Tests
{
    [TestClass]
    public class RenamerTests
    {
        private const string SampleSource = @"
using System;

namespace SampleAssembly.App
{
    public interface ICommand
    {
        void Execute();
    }

    public abstract class BaseCommand : ICommand
    {
        public static string Banner = ""Sample"";
        public abstract void Execute();
        public void Helper() { Console.WriteLine(Banner); }
    }

    public class HelloCommand : BaseCommand
    {
        public const int ConstantValue = 42;

        public override void Execute()
        {
            Helper();
        }

        public void NonVirtual()
        {
            Console.WriteLine(""Non virtual method"");
        }

        public int MutableField = 1;
    }
}

namespace External.Library
{
    public class ExternalType
    {
        public void Dummy() { }
    }
}
";

        [TestMethod]
        public void SymbolRenamer_LeavesVirtualMembersIntact()
        {
            var assemblyPath = CompileSampleAssembly();

            var assembly = Assembly.UnsafeLoadFrom(assemblyPath);
            using ModuleDefMD module = ModuleDefMD.Load(assemblyPath);

            var type = module.Types.First(t => t.Name == "HelloCommand");
            var nonVirtualMethod = type.Methods.First(m => m.Name == "NonVirtual");
            var virtualMethod = type.Methods.First(m => m.Name == "Execute");
            var field = type.Fields.First(f => f.Name == "MutableField");
            var externalType = module.Types.First(t => t.Name == "ExternalType");

            string originalNamespace = type.Namespace?.String ?? string.Empty;
            string originalExternalNamespace = externalType.Namespace?.String ?? string.Empty;
            string originalTypeName = type.Name;
            string originalNonVirtualName = nonVirtualMethod.Name;
            string originalVirtualName = virtualMethod.Name;
            string originalFieldName = field.Name;

            ChangeMethodsName.Fire(module, assembly);

            Assert.AreNotEqual(originalNamespace, type.Namespace?.String ?? string.Empty, "App namespace should be obfuscated");
            Assert.AreNotEqual(originalTypeName, type.Name, "Type name should be obfuscated");
            Assert.AreNotEqual(originalNonVirtualName, nonVirtualMethod.Name, "Non-virtual method should be obfuscated");
            Assert.AreNotEqual(originalFieldName, field.Name, "Field name should be obfuscated");
            Assert.AreEqual(originalVirtualName, virtualMethod.Name, "Virtual override must keep original name");
            Assert.AreNotEqual(originalExternalNamespace, externalType.Namespace?.String ?? string.Empty, "External namespaces should also be obfuscated");
        }

        private static string CompileSampleAssembly()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "yetAnotherObfuscatorTests");
            Directory.CreateDirectory(tempDir);
            string outputPath = Path.Combine(tempDir, "SampleAssembly.exe");

            using CSharpCodeProvider provider = new CSharpCodeProvider();
            var parameters = new CompilerParameters
            {
                GenerateExecutable = true,
                OutputAssembly = outputPath,
                CompilerOptions = "/target:exe"
            };

            parameters.ReferencedAssemblies.Add("System.dll");
            parameters.ReferencedAssemblies.Add("mscorlib.dll");

            CompilerResults results = provider.CompileAssemblyFromSource(parameters, SampleSource);
            if (results.Errors.HasErrors)
            {
                var errors = string.Join(Environment.NewLine, results.Errors.Cast<CompilerError>());
                Assert.Fail("Failed to compile sample assembly:{0}{1}", Environment.NewLine, errors);
            }

            return outputPath;
        }
    }
}
