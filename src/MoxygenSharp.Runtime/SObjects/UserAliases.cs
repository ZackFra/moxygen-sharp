namespace Apex.SObjects;

public partial class User
{
    // Auth.UserData.username makes this spelling known to name resolution.
    public string username { get => Username; set => Username = value; }
}
