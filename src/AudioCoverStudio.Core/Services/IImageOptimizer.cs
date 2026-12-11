namespace AudioCoverStudio.Core.Services;

public interface IImageOptimizer
{
    /// <summary>
    /// Resizes and/or re-encodes an image byte array if it exceeds maxDimension or needs JPEG conversion.
    /// Returns the original bytes if optimization does not reduce size or is unnecessary.
    /// </summary>
    byte[] Optimize(byte[] imageBytes, int maxDimension, int jpegQuality, bool convertPngToJpeg, out bool changed);
}
