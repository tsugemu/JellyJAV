namespace Tests
{
    using JellyfinJav.Providers;
    using NUnit.Framework;

    [TestFixture]
    public class UtilityTest
    {
        [TestCase("ABP-200", "ABP-200")]
        [TestCase("ABP-200.mkv", "ABP-200")]
        [TestCase("abp200.mkv", "ABP-200")]
        [TestCase("ABP200.mkv", "ABP-200")]
        [TestCase("some random text abp-200 more random text.mkv", "ABP-200")]
        [TestCase("/media/videos/SSIS-001/SSIS-001.mp4", "SSIS-001")]
        [TestCase(@"D:\JAV\ssni643.mp4", "SSNI-643")]
        [TestCase(null, null)]
        [TestCase("", null)]
        [TestCase("   ", null)]
        [TestCase("Holiday video", null)]
        public void TestExtractCodeFromFilename(string? input, string? expected)
        {
            Assert.That(Utility.ExtractCodeFromFilename(input), Is.EqualTo(expected));
        }
    }
}
