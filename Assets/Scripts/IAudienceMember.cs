/// <summary>
/// Anything that can sit in the audience: the procedural figures (ProceduralAudienceMember)
/// or rigged Mixamo characters (AudienceMember).
/// </summary>
public interface IAudienceMember
{
    void Murmur();
    void Applaud(float delay);
}
