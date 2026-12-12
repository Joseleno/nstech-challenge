namespace OrderService.Application.Abstractions;

// The key belongs to whoever sent it (the token subject) and points to the order it created. RequestHash is the 32-byte
// SHA-256 from RequestFingerprint; a record compares arrays by reference, so compare the hash by content.
public sealed record IdempotencyRecord(string PrincipalId, string Key, byte[] RequestHash, Guid OrderId);
