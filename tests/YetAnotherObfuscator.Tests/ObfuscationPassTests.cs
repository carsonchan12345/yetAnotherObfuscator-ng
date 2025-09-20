using System;
using System.CodeDom.Compiler;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using dnlib.DotNet;
using dnlib.DotNet.Emit;
using dnlib.DotNet.Writer;
using Microsoft.CSharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using yetAnotherObfuscator;

namespace YetAnotherObfuscator.Tests
{
    [TestClass]
    public class ObfuscationPassTests
    {
        [TestMethod]
        public void ConstantObfuscator_PreservesReturnValue()
        {
            string source = @"
using System;

namespace SampleAssembly.Constants
{
    public static class Calculator
    {
        public static int GetMagicNumber()
        {
            return 123456789;
        }
    }
}
";

            string assemblyPath = CompileAssembly(source);
            using (ModuleDefMD module = ModuleDefMD.Load(assemblyPath))
            {
                ConstantObfuscator.Apply(module);
                string obfuscatedPath = WriteModule(module, assemblyPath, "const");

                var assembly = Assembly.LoadFile(obfuscatedPath);
                var calculator = assembly.GetType("SampleAssembly.Constants.Calculator");
                var method = calculator.GetMethod("GetMagicNumber");
                int result = (int)method.Invoke(null, null);
                Assert.AreEqual(123456789, result);

                using (var obfModule = ModuleDefMD.Load(obfuscatedPath))
                {
                    var targetMethod = obfModule.GetTypes()
                        .First(t => t.Name == "Calculator")
                        .Methods.First(m => m.Name == "GetMagicNumber");
                    Assert.IsTrue(targetMethod.Body.Instructions.Any(i => i.OpCode == OpCodes.Xor),
                        "Expected obfuscated method to contain XOR instruction");
                }
            }
        }

        [TestMethod]
        public void ResourceObfuscator_PreservesResourceAccess()
        {
            string source = @"
using System;
using System.IO;
using System.Reflection;

namespace SampleAssembly.Resources
{
    public static class ResourceUser
    {
        public static string GetMessage()
        {
            var assembly = Assembly.GetExecutingAssembly();
            using (var reader = new StreamReader(assembly.GetManifestResourceStream(""SampleAssembly.Resources.message.txt"")))
            {
                return reader.ReadToEnd();
            }
        }
    }
}
";

            string tempDir = CreateTempDirectory();
            string resourceFile = Path.Combine(tempDir, "message.txt");
            const string message = "Secret message";
            File.WriteAllText(resourceFile, message);

            string assemblyPath = CompileAssembly(source, resourceFile, "SampleAssembly.Resources.message.txt");
            using (ModuleDefMD module = ModuleDefMD.Load(assemblyPath))
            {
                var resource = module.Resources.OfType<EmbeddedResource>().First();
                string originalName = resource.Name;
                var reader = resource.CreateReader();
                string originalContent = Encoding.UTF8.GetString(reader.ReadBytes((int)reader.Length));
                Assert.AreEqual(message, originalContent);

                ResourceObfuscator.Apply(module);
                string obfuscatedName = module.Resources.OfType<EmbeddedResource>().First().Name;
                Assert.AreNotEqual(originalName, obfuscatedName);
                string obfuscatedPath = WriteModule(module, assemblyPath, "resources");

                var assembly = Assembly.LoadFile(obfuscatedPath);
                var userType = assembly.GetType("SampleAssembly.Resources.ResourceUser");
                var method = userType.GetMethod("GetMessage");
                string result = (string)method.Invoke(null, null);
                Assert.AreEqual(message, result);

                using (var obfModule = ModuleDefMD.Load(obfuscatedPath))
                {
                    var obfResource = obfModule.Resources.OfType<EmbeddedResource>().First();
                    Assert.AreNotEqual(originalName, obfResource.Name);
                    var encryptedReader = obfResource.CreateReader();
                    var encryptedData = encryptedReader.ReadBytes((int)encryptedReader.Length);
                    string decrypted = Encoding.UTF8.GetString(encryptedData);
                    Assert.AreNotEqual(message, decrypted, "Resource data should be encrypted at rest");
                }
            }
        }

        [TestMethod]
        public void AssemblyMetadataObfuscator_ObfuscatesAssemblyIdentity()
        {
            string source = @"
using System.Reflection;

[assembly: AssemblyTitle(""SampleTitle"")]
[assembly: AssemblyDescription(""SampleDescription"")]
[assembly: AssemblyProduct(""SampleProduct"")]
[assembly: AssemblyCompany(""SampleCompany"")]

namespace SampleAssembly.Meta
{
    public static class Entry
    {
        public static string GetAssemblyName()
        {
            return Assembly.GetExecutingAssembly().GetName().Name;
        }
    }
}
";

            string assemblyPath = CompileAssembly(source);
            using (ModuleDefMD module = ModuleDefMD.Load(assemblyPath))
            {
                string originalName = module.Assembly.Name.String;
                string originalModuleName = module.Name;
                string originalTitle = module.Assembly.CustomAttributes
                    .FirstOrDefault(a => a.AttributeType.FullName == "System.Reflection.AssemblyTitleAttribute")?
                    .ConstructorArguments[0].Value as string;

                AssemblyMetadataObfuscator.Apply(module);
                string obfuscatedPath = WriteModule(module, assemblyPath, "assembly");

                var obfAssembly = Assembly.LoadFile(obfuscatedPath);
                Assert.AreNotEqual(originalName, obfAssembly.GetName().Name);

                using (var obfModule = ModuleDefMD.Load(obfuscatedPath))
                {
                    Assert.AreNotEqual(originalModuleName, obfModule.Name);
                    var titleAttr = obfModule.Assembly.CustomAttributes
                        .FirstOrDefault(a => a.AttributeType.FullName == "System.Reflection.AssemblyTitleAttribute");
                    if (titleAttr != null && titleAttr.ConstructorArguments.Count > 0)
                    {
                        var newTitle = titleAttr.ConstructorArguments[0].Value as string;
                        Assert.AreNotEqual(originalTitle, newTitle);
                    }
                }
            }
        }

        [TestMethod]
        public void VariableObfuscator_RenamesMethodParameters()
        {
            string source = @"
using System;

namespace SampleAssembly.Variables
{
    public class Worker
    {
        public void DoWork(int count, string message)
        {
            string local = message + count;
            Console.WriteLine(local);
        }
    }
}
";

            string assemblyPath = CompileAssembly(source);
            using (ModuleDefMD module = ModuleDefMD.Load(assemblyPath))
            {
                var workerType = module.Types.First(t => t.Name == "Worker");
                var method = workerType.Methods.First(m => m.Name == "DoWork");
                var originalNames = method.Parameters
                    .Where(p => p.IsNormalMethodParameter)
                    .Select(p => p.Name)
                    .ToArray();

                VariableObfuscator.Apply(module);
                string obfuscatedPath = WriteModule(module, assemblyPath, "variables");

                using (var obfModule = ModuleDefMD.Load(obfuscatedPath))
                {
                    var obfMethod = obfModule.Types.First(t => t.Name == "Worker").Methods.First(m => m.Name == "DoWork");
                    var obfNames = obfMethod.Parameters
                        .Where(p => p.IsNormalMethodParameter)
                        .Select(p => p.Name)
                        .ToArray();

                    CollectionAssert.AllItemsAreNotNull(obfNames);
                    for (int i = 0; i < obfNames.Length; i++)
                    {
                        Assert.AreNotEqual(originalNames[i], obfNames[i]);
                    }
                }
            }
        }

        [TestMethod]
        public void VirtualizationObfuscator_VirtualizesMethod()
        {
            string source = @"
using System;

namespace SampleAssembly.Virtualization
{
    public class Calculator
    {
        public int Compute(int a, int b)
        {
            int sum = a + b;
            return sum * 2;
        }
    }
}
";

            string assemblyPath = CompileAssembly(source);
            using (ModuleDefMD module = ModuleDefMD.Load(assemblyPath))
            {
                VirtualizationObfuscator.Apply(module);
                string obfuscatedPath = WriteModule(module, assemblyPath, "vm");

                var assembly = Assembly.LoadFile(obfuscatedPath);
                var type = assembly.GetType("SampleAssembly.Virtualization.Calculator");
                dynamic instance = Activator.CreateInstance(type);
                int result = instance.Compute(3, 4);
                Assert.AreEqual(14, result);

                using (var obfModule = ModuleDefMD.Load(obfuscatedPath))
                {
                    Assert.IsTrue(obfModule.Types.Any(t => t.Name == nameof(VirtualizationInterpreter)));
                    var method = obfModule.Types.First(t => t.Name == "Calculator").Methods.First(m => m.Name == "Compute");
                    Assert.IsTrue(method.Body.Instructions.Any(i => i.OpCode == OpCodes.Call && i.Operand is MethodDef md && md.Name == nameof(VirtualizationInterpreter.Execute)));
                }
            }
        }

        private static string CompileAssembly(string source, string embeddedResource = null, string resourceName = null)
        {
            string tempDir = CreateTempDirectory();
            string outputPath = Path.Combine(tempDir, Guid.NewGuid().ToString("N") + ".exe");

            using (var provider = new CSharpCodeProvider())
            {
                var parameters = new CompilerParameters
                {
                    GenerateExecutable = true,
                    OutputAssembly = outputPath,
                    CompilerOptions = "/target:exe",
                };

                parameters.ReferencedAssemblies.Add("System.dll");
                parameters.ReferencedAssemblies.Add("mscorlib.dll");
                parameters.ReferencedAssemblies.Add("System.Core.dll");

                if (!string.IsNullOrEmpty(embeddedResource) && File.Exists(embeddedResource))
                {
                    string name = resourceName ?? Path.GetFileName(embeddedResource);
                    parameters.EmbeddedResources.Add(embeddedResource + "," + name);
                }

                var results = provider.CompileAssemblyFromSource(parameters, source);
                if (results.Errors.HasErrors)
                {
                    var errors = string.Join(Environment.NewLine, results.Errors.Cast<CompilerError>());
                    Assert.Fail("Failed to compile sample assembly:{0}{1}", Environment.NewLine, errors);
                }
            }

            return outputPath;
        }

        private static string WriteModule(ModuleDefMD module, string originalPath, string suffix)
        {
            string directory = Path.GetDirectoryName(originalPath);
            string filename = Path.GetFileNameWithoutExtension(originalPath) + $"_{suffix}.exe";
            string outputPath = Path.Combine(directory, filename);

            var options = new ModuleWriterOptions(module)
            {
                Logger = DummyLogger.NoThrowInstance
            };
            options.MetadataOptions.Flags |= MetadataFlags.KeepOldMaxStack;
            module.Write(outputPath, options);
            return outputPath;
        }

        private static string CreateTempDirectory()
        {
            string path = Path.Combine(Path.GetTempPath(), "yetAnotherObfuscator", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(path);
            return path;
        }
    }
}
