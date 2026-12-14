using System.Buffers.Binary;
using System.Security.Cryptography;

namespace CleanArchitecture.Infrastructure.Push;

/// <summary>Verschlüsselung einer Web-Push-Nachricht (RFC 8291 mit <c>aes128gcm</c>, RFC 8188), nur ein Datensatz.</summary>
public static class WebPushEncryption
{
    private const int RecordSize = 4096;
    private const int PointLength = 65;
    private const int TagLength = 16;

    /// <summary>Liest einen Punkt auf P-256 in unkomprimierter Form (0x04, X, Y).</summary>
    public static ECPoint ReadPoint(byte[] point)
        => point is { Length: PointLength } && point[0] == 4
            ? new ECPoint { X = point[1..33], Y = point[33..] }
            : throw new CryptographicException("Kein unkomprimierter Punkt auf P-256.");

    public static byte[] WritePoint(ECPoint point) => [4, .. point.X!, .. point.Y!];

    public static byte[] Encrypt(byte[] plaintext, byte[] receiverPublicKey, byte[] authSecret, ECDiffieHellman senderKey, byte[] salt)
    {
        using var receiver = ECDiffieHellman.Create(
            new ECParameters { Curve = ECCurve.NamedCurves.nistP256, Q = ReadPoint(receiverPublicKey) });
        var senderPublicKey = WritePoint(senderKey.ExportParameters(includePrivateParameters: false).Q);

        var secret = senderKey.DeriveRawSecretAgreement(receiver.PublicKey);
        byte[] keyInfo = [.. "WebPush: info\0"u8, .. receiverPublicKey, .. senderPublicKey];
        var inputKey = Derive(secret, authSecret, keyInfo, 32);
        var key = Derive(inputKey, salt, "Content-Encoding: aes128gcm\0"u8.ToArray(), 16);
        var nonce = Derive(inputKey, salt, "Content-Encoding: nonce\0"u8.ToArray(), 12);

        // 0x02 markiert das Ende des letzten Datensatzes.
        byte[] record = [.. plaintext, 2];
        var cipher = new byte[record.Length];
        var tag = new byte[TagLength];
        using (var aes = new AesGcm(key, TagLength))
        {
            aes.Encrypt(nonce, record, cipher, tag);
        }

        var recordSize = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(recordSize, RecordSize);
        return [.. salt, .. recordSize, PointLength, .. senderPublicKey, .. cipher, .. tag];
    }

    private static byte[] Derive(byte[] inputKey, byte[] salt, byte[] info, int length)
        => HKDF.DeriveKey(HashAlgorithmName.SHA256, inputKey, length, salt, info);
}
