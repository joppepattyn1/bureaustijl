using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;

namespace Bureaustijl.Services
{
    sealed class Update
    {
        public Version Version;
        public string Sha256;
        public string Notes;
        public string FileName => "Bureaustijl-" + Version.ToString(3) + ".exe";
    }

    /// <summary>
    /// Zoekt en installeert nieuwe versies. update.txt bestaat uit een handtekening (regel 1) en daaronder versie, controlegetal en nieuws.
    /// Alleen wie de geheime sleutel heeft kan een geldige update maken, ook als iemand anders bij de GitHub-repo zou kunnen.
    /// </summary>
    static class Updater
    {
        // Voor de test met een nagebootste server; de handtekening wordt ook dan gecontroleerd.
        static readonly string Address = Environment.GetEnvironmentVariable("BUREAUSTIJL_UPDATES") ?? "https://raw.githubusercontent.com/joppepattyn1/bureaustijl/download/";
        public const string DownloadPage = "https://github.com/joppepattyn1/bureaustijl";
        const string Modulus = "qUrGI+IoZIz7YkU6whvWEvaCi7zoRlicv8UTFvYXiZwwFQIb1s0Cc1k4NARRDTPcHq78VjRSLv7BjNjEAGDvKqvhi0m6CHNY12Zk4Ro6LbSZZ+/VURP+EtOr/qeOWQdvCJU2VTcvfI7baBhg2YjMGjLNi7zIq4TrCCT+Z1M4VMR8v2D4aUG3E1zfyIWwf6HyoxHdCQZT1X8NoIBzeIpsJx80V2ANwb3jPVEuxtkv3139b0I9tg0W8OY8NwcfJmA6No31WAWQp66BsD3nznMGjL7nbZ7NhR7hrkXNfpdrI4Gc11RATTQmT8VWuwLOwc0Oo438Z91gDRM9CUfgnWaeM5orkX2oG7braHUU2q76sqnTsDbzHGPwie+FHkVwSPy8FWkzJ032mr+5CwK/MHa1I6r+mfJ+5K/NrqxVliwiuM+SGDIYjYeA/vlXq7WVi92HMj4tqmSbpKs1NSsTSclMt+pFAuW1N3AFGAbq+XHH/ZlFuRblu2qUpxBgZebfvAJ9";
        const int MaxSize = 50 * 1024 * 1024;

        public static Version Current { get; } = Normal(Assembly.GetExecutingAssembly().GetName().Version);
        static string Exe => Assembly.GetExecutingAssembly().Location;
        static Version Normal(Version v) => new Version(v.Major, v.Minor, Math.Max(0, v.Build));

        static HttpClient Client()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(60), MaxResponseContentBufferSize = MaxSize };
            client.DefaultRequestHeaders.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true };
            return client;
        }

        /// <summary>Geeft de nieuwere versie, of null als je de nieuwste al hebt.</summary>
        public static async Task<Update> Check()
        {
            byte[] raw;
            using (var client = Client()) raw = await client.GetByteArrayAsync(Address + "update.txt").ConfigureAwait(false);
            var update = Parse(raw);
            return update.Version > Current ? update : null;
        }

        internal static Update Parse(byte[] raw)
        {
            int line = Array.IndexOf(raw, (byte)'\n');
            if (line < 1) throw new InvalidDataException("De update-informatie is onvolledig.");
            var signature = Convert.FromBase64String(Encoding.ASCII.GetString(raw, 0, line).Trim());
            var body = raw.Skip(line + 1).ToArray();
            using (var rsa = RSA.Create())
            {
                rsa.ImportParameters(new RSAParameters { Modulus = Convert.FromBase64String(Modulus), Exponent = new byte[] { 1, 0, 1 } });
                if (!rsa.VerifyData(body, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
                    throw new CryptographicException("De update heeft geen geldige handtekening en is geweigerd.");
            }
            var lines = Encoding.UTF8.GetString(body).Split(new[] { '\n' }, 3);
            if (lines.Length < 3) throw new InvalidDataException("De update-informatie is onvolledig.");
            return new Update { Version = Normal(Version.Parse(lines[0].Trim())), Sha256 = lines[1].Trim(), Notes = lines[2].Trim() };
        }

        /// <summary>Haalt de nieuwe versie op, controleert die, zet hem op de plaats van dit programma en start hem.</summary>
        public static async Task Install(Update update)
        {
            byte[] data;
            using (var client = Client()) data = await client.GetByteArrayAsync(Address + update.FileName).ConfigureAwait(false);
            string hash;
            using (var sha = SHA256.Create()) hash = BitConverter.ToString(sha.ComputeHash(data)).Replace("-", "");
            if (!hash.Equals(update.Sha256, StringComparison.OrdinalIgnoreCase)) throw new CryptographicException("Het gedownloade bestand is beschadigd en is geweigerd.");

            string fresh = Exe + ".nieuw", old = Exe + ".oud";
            File.WriteAllBytes(fresh, data);
            if (File.Exists(old)) File.Delete(old);
            File.Move(Exe, old); // een draaiend programma mag wel hernoemd, maar niet overschreven worden
            try { File.Move(fresh, Exe); }
            catch { File.Move(old, Exe); throw; }
            Process.Start(new ProcessStartInfo(Exe, "--bijgewerkt " + Process.GetCurrentProcess().Id) { UseShellExecute = false });
        }

        /// <summary>Na een update: wacht tot de oude versie gestopt is en ruim die op.</summary>
        public static void Finish(int oldProcess)
        {
            try { using (var p = Process.GetProcessById(oldProcess)) p.WaitForExit(15000); } catch (ArgumentException) { /* al gestopt */ }
            for (int i = 0; i < 10; i++)
                try { File.Delete(Exe + ".oud"); return; }
                catch (Exception x) when (x is IOException || x is UnauthorizedAccessException) { System.Threading.Thread.Sleep(200); }
        }
    }
}
