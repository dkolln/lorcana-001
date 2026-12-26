using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;

namespace Lorcana_001.Tests
{
    /// <summary>
    /// A throwaway web root, deleted when the test finishes.
    /// </summary>
    internal sealed class TestWebRoot : IWebHostEnvironment, IDisposable
    {
        public TestWebRoot()
        {
            WebRootPath = Path.Combine(Path.GetTempPath(), "lorcana-tests-" + Guid.NewGuid());
            Directory.CreateDirectory(Path.Combine(WebRootPath, "data"));
            ContentRootPath = Path.Combine(WebRootPath, "content");
        }

        public string DataFile(string name) => Path.Combine(WebRootPath, "data", name);

        public void Dispose()
        {
            try { Directory.Delete(WebRootPath, recursive: true); } catch { }
        }

        public string WebRootPath { get; set; }
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "Lorcana_001.Tests";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; }
        public string EnvironmentName { get; set; } = "Test";
    }
}
