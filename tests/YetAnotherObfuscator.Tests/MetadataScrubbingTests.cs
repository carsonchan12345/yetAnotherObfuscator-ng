using System.Reflection;
using dnlib.DotNet;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using yetAnotherObfuscator;

namespace YetAnotherObfuscator.Tests
{
    [TestClass]
    public class MetadataScrubbingTests
    {
        [TestMethod]
        public void ScrubMetadataDisabled_PreservesAssemblyIdentity()
        {
            string assemblyPath = TestAssemblyFactory.CompileSampleAssembly();
            using ModuleDefMD module = ModuleDefMD.Load(assemblyPath);
            Assembly assembly = Assembly.UnsafeLoadFrom(assemblyPath);

            string originalAssemblyName = module.Assembly.Name.String;
            string originalModuleName = module.Name;

            var options = new ObfuscationOptions
            {
                EncryptStrings = false,
                Rename = true,
                ScrubMetadata = false,
                Variables = false,
                Virtualize = false,
                Constants = false,
                Arithmetic = false,
                FakeEh = false,
                Resources = false,
                ControlFlow = false,
                ControlFlowOptions = new ControlFlow.ControlFlowOptions()
            };

            ObfuscationPipeline.Apply(module, assembly, options);

            Assert.AreEqual(originalAssemblyName, module.Assembly.Name.String, "Assembly name should remain unchanged when metadata scrubbing is disabled.");
            Assert.AreEqual(originalModuleName, module.Name, "Module name should remain unchanged when metadata scrubbing is disabled.");
        }

        [TestMethod]
        public void ScrubMetadataEnabled_RandomizesAssemblyIdentity()
        {
            string assemblyPath = TestAssemblyFactory.CompileSampleAssembly();
            using ModuleDefMD module = ModuleDefMD.Load(assemblyPath);
            Assembly assembly = Assembly.UnsafeLoadFrom(assemblyPath);

            string originalAssemblyName = module.Assembly.Name.String;
            string originalModuleName = module.Name;

            var options = new ObfuscationOptions
            {
                EncryptStrings = false,
                Rename = true,
                ScrubMetadata = true,
                Variables = false,
                Virtualize = false,
                Constants = false,
                Arithmetic = false,
                FakeEh = false,
                Resources = false,
                ControlFlow = false,
                ControlFlowOptions = new ControlFlow.ControlFlowOptions()
            };

            ObfuscationPipeline.Apply(module, assembly, options);

            Assert.AreNotEqual(originalAssemblyName, module.Assembly.Name.String, "Assembly name should change when metadata scrubbing is enabled.");
            Assert.AreNotEqual(originalModuleName, module.Name, "Module name should change when metadata scrubbing is enabled.");
            StringAssert.EndsWith(module.Name, ".exe");
        }
    }
}
