using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using PortableVoicemail.Models;

namespace PortableVoicemail.Services;

public interface IKeyService {
	public string GenerateRandomSecureUniqueString(int length);
	public byte[] GenerateDerivedSecret(string name, int length);

	public byte[] NtfySecret { get; }
}

public class KeyService : IKeyService {
	private readonly byte[] _mainSecret;
	private readonly ILogger<KeyService> _logger;

	public byte[] NtfySecret { get; private set; }

	public KeyService(IConfiguration config, IOptions<VoicemailConfig> options, ILogger<KeyService> logger) {
		this._logger = logger;
		
		var secret = config.GetValue<string>("MainSecret");
		
		if (!string.IsNullOrEmpty(secret)) {
			this._mainSecret = Encoding.UTF8.GetBytes(secret);
			this.NtfySecret = this.GenerateDerivedSecret("ntfy-topic", 32);

			return;
		}
		
		var secretPath = Path.Join(options.Value.DataDir, "MainSecret.key");

		if (File.Exists(secretPath))
		{
			this._mainSecret = File.ReadAllBytes(secretPath);
			this.NtfySecret = this.GenerateDerivedSecret("ntfy-topic", 32);

			return;
		}
		
		secret = this.GenerateRandomSecureUniqueString(32);
		logger.LogWarning("No main secret provided in config or file, using a randomly generated one now and save it to data directory");
		
		this._mainSecret = Encoding.UTF8.GetBytes(secret);
		
		this.NtfySecret = this.GenerateDerivedSecret("ntfy-topic", 32);
		
		File.WriteAllBytes(secretPath, this._mainSecret);
	}

	/// <summary>
	/// Generate a derived secret from the main secret. Use this if you need a secret for anything.
	/// </summary>
	/// <param name="name">A name, info or descriptor for the secret (usually service name)</param>
	/// <param name="length">length of the secret</param>
	/// <returns></returns>
	public byte[] GenerateDerivedSecret(string name, int length) {
		var nameBytes = Encoding.UTF8.GetBytes(name);
		var salt = SHA256.HashData(nameBytes);
	
		this._logger.LogInformation($"Derived secret generated: {name}");
		
		return HKDF.DeriveKey(HashAlgorithmName.SHA256, this._mainSecret, length, salt, nameBytes);
	}

	/// <summary>
	/// Generate a random secure unique string of a given length as hexadecimal.
	/// </summary>
	/// <param name="length"></param>
	/// <returns>hexadecimal random bytes</returns>
	public string GenerateRandomSecureUniqueString(int length) {
		using var rng = RandomNumberGenerator.Create();
		var bytes = new byte[length];
		rng.GetBytes(bytes);
		return Convert.ToHexString(bytes);
	}
}