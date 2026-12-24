using System.Security.Cryptography;

namespace Bloxstrap.Core
{
    /// <summary>
    /// Baixa um arquivo para ".part", confere o MD5 e só então o coloca no destino.
    /// Um download interrompido nunca deixa um arquivo incompleto com o nome final.
    /// </summary>
    public sealed class PackageDownloader
    {
        private const int BufferSize = 128 * 1024;

        private readonly HttpClient _http;
        private readonly Action<string> _log;

        public int MaxTries { get; init; } = 5;

        /// <summary>Tempo máximo sem receber nenhum byte antes de desistir da tentativa.</summary>
        public TimeSpan StallTimeout { get; init; } = TimeSpan.FromSeconds(30);

        public TimeSpan RetryDelay { get; init; } = TimeSpan.FromMilliseconds(500);

        public PackageDownloader(HttpClient http, Action<string> log)
        {
            _http = http;
            _log = log;
        }

        /// <param name="onBytes">Recebe os bytes baixados; recebe um valor negativo quando uma tentativa é descartada.</param>
        public async Task DownloadAsync(string url, string destination, string expectedMd5, Action<long> onBytes, CancellationToken token)
        {
            string partPath = destination + ".part";

            for (int attempt = 1; ; attempt++)
            {
                token.ThrowIfCancellationRequested();

                long received = 0;

                try
                {
                    string hash = await DownloadOnce(url, partPath, count => { received += count; onBytes(count); }, token);

                    if (!hash.Equals(expectedMd5, StringComparison.OrdinalIgnoreCase))
                        throw new PackageChecksumException($"Failed to verify download of {url}\n\nExpected hash: {expectedMd5}\nGot hash: {hash}");

                    File.Move(partPath, destination, true);
                    return;
                }
                catch (Exception ex)
                {
                    TryDelete(partPath);

                    if (received != 0)
                        onBytes(-received);

                    if (token.IsCancellationRequested)
                        throw new OperationCanceledException(token);

                    _log($"Attempt {attempt}/{MaxTries} failed after {received} bytes: {ex.GetType().Name}: {ex.Message}");

                    if (attempt >= MaxTries)
                        throw;

                    // algumas redes quebram o HTTPS da CDN. o MD5 veio por HTTPS, então o conteúdo continua sendo conferido
                    if (ex is IOException && url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
                    {
                        _log("Retrying over HTTP...");
                        url = "http://" + url["https://".Length..];
                    }
                }

                await Task.Delay(RetryDelay * Math.Pow(2, attempt - 1), token);
            }
        }

        private async Task<string> DownloadOnce(string url, string partPath, Action<long> onBytes, CancellationToken token)
        {
            using var stallSource = CancellationTokenSource.CreateLinkedTokenSource(token);
            stallSource.CancelAfter(StallTimeout);

            try
            {
                using var response = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, stallSource.Token);
                response.EnsureSuccessStatusCode();

                await using var source = await response.Content.ReadAsStreamAsync(stallSource.Token);
                await using var file = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None, BufferSize, true);
                using var md5 = IncrementalHash.CreateHash(HashAlgorithmName.MD5);

                var buffer = new byte[BufferSize];

                while (true)
                {
                    stallSource.CancelAfter(StallTimeout);

                    int count = await source.ReadAsync(buffer, stallSource.Token);

                    if (count == 0)
                        break;

                    md5.AppendData(buffer, 0, count);
                    await file.WriteAsync(buffer.AsMemory(0, count), stallSource.Token);
                    onBytes(count);
                }

                return Convert.ToHexString(md5.GetHashAndReset()).ToLowerInvariant();
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {
                throw new TimeoutException($"No data received for {StallTimeout.TotalSeconds:0.#} seconds");
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
            }
        }
    }

    public class PackageChecksumException : Exception
    {
        public PackageChecksumException(string message) : base(message) { }
    }
}
