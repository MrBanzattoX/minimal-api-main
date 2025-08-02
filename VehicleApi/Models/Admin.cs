namespace VehicleApi.Models;

public class Admin
{
    public string Username { get; set; } = null!;
    public string Password { get; set; } = null!; // Só para exemplo, guarde com hash em produção!
}
