namespace SistemaKyoGroup.Models;

public interface ICatalogoNombre
{
    int Id { get; set; }
    string Nombre { get; set; }
}

public class ProveedorSubrubro : ICatalogoNombre
{
    public int Id { get; set; }
    public string Nombre { get; set; } = null!;
}

public class ProveedorFormaPago : ICatalogoNombre
{
    public int Id { get; set; }
    public string Nombre { get; set; } = null!;
}
