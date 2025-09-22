using System;
using System.CodeDom.Compiler;
using System.IO;
using System.Linq;
using Microsoft.CSharp;

namespace YetAnotherObfuscator.Tests
{
    internal static class TestAssemblyFactory
    {
        public const string BasicSampleSource = @"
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

        public static string CompileSampleAssembly(string source = BasicSampleSource)
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "yetAnotherObfuscatorTests", Guid.NewGuid().ToString("N"));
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

            CompilerResults results = provider.CompileAssemblyFromSource(parameters, source);
            if (results.Errors.HasErrors)
            {
                var errors = string.Join(Environment.NewLine, results.Errors.Cast<CompilerError>());
                throw new InvalidOperationException("Failed to compile sample assembly:" + Environment.NewLine + errors);
            }

            return outputPath;
        }
    }
}
