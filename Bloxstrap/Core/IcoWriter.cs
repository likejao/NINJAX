namespace Bloxstrap.Core
{
    /// <summary>
    /// Monta um arquivo .ico. Os tamanhos pequenos vão sem compressão, porque nem toda parte do Windows lê PNG neles.
    /// </summary>
    public static class IcoWriter
    {
        private const int EntrySize = 16;

        /// <param name="bitmaps">Imagens quadradas em BGRA, linha por linha de cima para baixo</param>
        /// <param name="png">Imagem de 256x256 já em PNG</param>
        public static byte[] Write(IEnumerable<(int Size, byte[] Pixels)> bitmaps, byte[] png)
        {
            var images = bitmaps.Select(x => (x.Size, Data: ToBitmap(x.Size, x.Pixels))).Append((Size: 256, Data: png)).ToList();

            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);

            writer.Write((short)0);
            writer.Write((short)1);
            writer.Write((short)images.Count);

            int offset = (int)stream.Position + images.Count * EntrySize;

            foreach (var image in images)
            {
                // 256 não cabe num byte e é gravado como 0
                writer.Write((byte)image.Size);
                writer.Write((byte)image.Size);
                writer.Write((short)0);
                writer.Write((short)1);
                writer.Write((short)32);
                writer.Write(image.Data.Length);
                writer.Write(offset);

                offset += image.Data.Length;
            }

            foreach (var image in images)
                writer.Write(image.Data);

            return stream.ToArray();
        }

        private static byte[] ToBitmap(int size, byte[] pixels)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream);

            int stride = size * 4;
            int maskStride = (size + 31) / 32 * 4;

            writer.Write(40);
            writer.Write(size);
            writer.Write(size * 2); // a imagem e a máscara
            writer.Write((short)1);
            writer.Write((short)32);
            writer.Write(new byte[24]);

            for (int y = size - 1; y >= 0; y--)
                writer.Write(pixels, y * stride, stride);

            // a transparência já está nos pixels
            writer.Write(new byte[maskStride * size]);

            return stream.ToArray();
        }
    }
}
