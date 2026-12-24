using System.Buffers.Binary;

namespace Bloxstrap.Core
{
    /// <summary>
    /// O celular grava a foto deitada e só anota, dentro do JPG, para que lado ela tem que ser girada.
    /// Quem abre a imagem sem ler essa anotação mostra a foto de lado.
    /// </summary>
    public static class PhotoRotation
    {
        private const int OrientationTag = 0x112;
        private const int EntrySize = 12;

        /// <returns>Quantos graus girar para a direita: 0, 90, 180 ou 270</returns>
        public static int GetDegrees(ReadOnlySpan<byte> file) => GetOrientation(FindExif(file)) switch
        {
            3 => 180,
            6 => 90,
            8 => 270,
            _ => 0
        };

        /// <summary>
        /// O JPG é uma fila de blocos: FF, tipo, tamanho (que conta os 2 bytes dele mesmo) e conteúdo
        /// </summary>
        private static ReadOnlySpan<byte> FindExif(ReadOnlySpan<byte> file)
        {
            const byte cameraBlock = 0xE1;
            const byte imageStart = 0xDA;

            if (!file.StartsWith(new byte[] { 0xFF, 0xD8 }))
                return default;

            for (int i = 2; i + 4 <= file.Length && file[i] == 0xFF && file[i + 1] != imageStart;)
            {
                int length = BinaryPrimitives.ReadUInt16BigEndian(file[(i + 2)..]);

                if (length < 2 || i + 2 + length > file.Length)
                    break;

                var content = file.Slice(i + 4, length - 2);

                if (file[i + 1] == cameraBlock && content.StartsWith("Exif\0\0"u8))
                    return content[6..];

                i += 2 + length;
            }

            return default;
        }

        private static int GetOrientation(ReadOnlySpan<byte> exif)
        {
            if (exif.Length < 8)
                return 0;

            bool little = exif[0] == 'I';
            uint list = little ? BinaryPrimitives.ReadUInt32LittleEndian(exif[4..]) : BinaryPrimitives.ReadUInt32BigEndian(exif[4..]);

            if (list > exif.Length - 2)
                return 0;

            int count = ReadUInt16(exif[(int)list..], little);
            var entries = exif[((int)list + 2)..];

            for (int i = 0; i < count && entries.Length >= EntrySize; i++, entries = entries[EntrySize..])
            {
                if (ReadUInt16(entries, little) == OrientationTag)
                    return ReadUInt16(entries[8..], little);
            }

            return 0;
        }

        private static int ReadUInt16(ReadOnlySpan<byte> data, bool little) =>
            little ? BinaryPrimitives.ReadUInt16LittleEndian(data) : BinaryPrimitives.ReadUInt16BigEndian(data);
    }
}
