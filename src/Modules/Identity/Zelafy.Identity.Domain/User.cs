namespace Zelafy.Identity.Domain;

/// <summary>
/// Quem entra no Zelafy, identificado pelo celular. O papel (cliente ou profissional) vem com o cadastro,
/// que é um passo seguinte ao primeiro login.
/// </summary>
public sealed class User
{
    private User(Guid id, PhoneNumber phone, DateTimeOffset createdAt, DateTimeOffset lastLoginAt)
    {
        Id = id;
        Phone = phone;
        CreatedAt = createdAt;
        LastLoginAt = lastLoginAt;
    }

    public Guid Id { get; }

    public PhoneNumber Phone { get; }

    public DateTimeOffset CreatedAt { get; }

    public DateTimeOffset LastLoginAt { get; private set; }

    public static User Register(Guid id, PhoneNumber phone, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(phone);
        return new User(id, phone, now, now);
    }

    public void RecordLogin(DateTimeOffset now) => LastLoginAt = now;
}
