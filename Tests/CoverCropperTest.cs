namespace Tests
{
    using JellyfinJav.Providers;
    using NUnit.Framework;
    using SkiaSharp;

    [TestFixture]
    public class CoverCropperTest
    {
        [Test]
        public void TestCropsJacketToFrontCover()
        {
            // 800x538 jacket: left half red (back), right 379px blue (front).
            var jacket = MakeImage(800, 538, (canvas) =>
            {
                canvas.Clear(SKColors.Red);
                using var paint = new SKPaint { Color = SKColors.Blue };
                canvas.DrawRect(SKRect.Create(421, 0, 379, 538), paint);
            });

            var ok = CoverCropper.TryCropFrontCover(jacket, out var cropped);

            Assert.That(ok, Is.True, CoverCropper.LoadError);
            Assert.That(cropped, Is.Not.Null);
            using var result = SKBitmap.Decode(cropped);
            Assert.Multiple(() =>
            {
                Assert.That(result.Width, Is.EqualTo(379));
                Assert.That(result.Height, Is.EqualTo(538));

                // Only the blue front cover should remain (jpeg is lossy, so compare loosely).
                var left = result.GetPixel(5, 269);
                var right = result.GetPixel(374, 269);
                Assert.That(left.Blue, Is.GreaterThan(200));
                Assert.That(left.Red, Is.LessThan(60));
                Assert.That(right.Blue, Is.GreaterThan(200));
            });
        }

        [Test]
        public void TestLeavesPosterAlone()
        {
            var poster = MakeImage(379, 538, canvas => canvas.Clear(SKColors.Green));

            var ok = CoverCropper.TryCropFrontCover(poster, out var cropped);

            Assert.That(ok, Is.True, CoverCropper.LoadError);
            Assert.That(cropped, Is.Null);
        }

        [Test]
        public void TestInvalidImageFails()
        {
            var ok = CoverCropper.TryCropFrontCover(new byte[] { 1, 2, 3, 4 }, out var cropped);

            Assert.That(ok, Is.False);
            Assert.That(cropped, Is.Null);
        }

        private static byte[] MakeImage(int width, int height, System.Action<SKCanvas> draw)
        {
            using var bitmap = new SKBitmap(width, height);
            using (var canvas = new SKCanvas(bitmap))
            {
                draw(canvas);
            }

            using var image = SKImage.FromBitmap(bitmap);
            using var data = image.Encode(SKEncodedImageFormat.Jpeg, 95);
            return data.ToArray();
        }
    }
}
