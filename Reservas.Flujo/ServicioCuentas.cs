using Reservas.Abstracciones;

namespace Reservas.Flujo;

public class ServicioCuentas : IServicioCuentas
{
    private readonly IRepositorioUsuarios _usuarios;

    public ServicioCuentas(IRepositorioUsuarios usuarios) => _usuarios = usuarios;

    public Usuario Validar(string correo, string clave)
    {
        var usuario = _usuarios.ObtenerPorCorreo(correo.Trim());

        if (usuario is null || !HasherClave.Verificar(clave, usuario.ClaveHash))
            throw new ReglaNegocioException("Correo o contraseña incorrectos.");

        return usuario;
    }

    public void Registrar(string correo, string nombre, string clave, RolUsuario rol)
    {
        if (_usuarios.ObtenerPorCorreo(correo) is not null) return;
        _usuarios.Agregar(new Usuario
        {
            Correo = correo,
            Nombre = nombre,
            ClaveHash = HasherClave.Hashear(clave),
            Rol = rol
        });
    }
}
