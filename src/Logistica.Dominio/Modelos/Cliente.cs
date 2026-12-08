using System;

namespace Logistica.Dominio
{
    /// <summary>TDA Cliente: quien envía o recibe paquetes.</summary>
    public class Cliente
    {
        public string Id { get; }
        public string Nombre { get; private set; }
        public string Telefono { get; private set; }
        public string Direccion { get; private set; }
        public string CodigoPostal { get; private set; }

        public Cliente(string id, string nombre, string telefono, string direccion, string codigoPostal)
        {
            Id = Validaciones.Requerido(id, nameof(id));
            Nombre = Validaciones.Requerido(nombre, nameof(nombre));
            Telefono = Validaciones.Telefono(telefono);
            Direccion = Validaciones.Requerido(direccion, nameof(direccion));
            CodigoPostal = Validaciones.CodigoPostal(codigoPostal);
        }

        public void ActualizarContacto(string telefono, string direccion, string codigoPostal)
        {
            Telefono = Validaciones.Telefono(telefono);
            Direccion = Validaciones.Requerido(direccion, nameof(direccion));
            CodigoPostal = Validaciones.CodigoPostal(codigoPostal);
        }

        public override string ToString() => $"{Nombre} ({Id})";
    }

    /// <summary>Reglas de validación compartidas por los TDAs del dominio (evita duplicar código).</summary>
    public static class Validaciones
    {
        /// <summary>Longitud del teléfono a 10 dígitos (México, sin lada internacional).</summary>
        public const int DigitosTelefono = 10;

        public static string Requerido(string? valor, string campo)
        {
            if (string.IsNullOrWhiteSpace(valor))
                throw new ArgumentException($"El campo '{campo}' es obligatorio.", campo);
            return valor.Trim();
        }

        /// <summary>Código postal mexicano: exactamente 5 dígitos.</summary>
        public static string CodigoPostal(string? cp)
        {
            cp = Requerido(cp, "codigoPostal");
            if (cp.Length != 5) throw new ArgumentException("El código postal debe tener 5 dígitos.", nameof(cp));
            foreach (char c in cp)
                if (c < '0' || c > '9') throw new ArgumentException("El código postal solo admite dígitos.", nameof(cp));
            return cp;
        }

        /// <summary>Teléfono de 10 dígitos (se ignoran espacios y guiones).</summary>
        public static string Telefono(string? telefono)
        {
            telefono = Requerido(telefono, "telefono");
            var limpio = new char[telefono.Length];
            int n = 0;
            foreach (char c in telefono)
            {
                if (c == ' ' || c == '-') continue;
                if (c < '0' || c > '9') throw new ArgumentException("El teléfono solo admite dígitos.", nameof(telefono));
                limpio[n++] = c;
            }
            if (n != DigitosTelefono) throw new ArgumentException($"El teléfono debe tener {DigitosTelefono} dígitos.", nameof(telefono));
            return new string(limpio, 0, n);
        }

        public static double Positivo(double valor, string campo, double maximo = double.MaxValue)
        {
            if (double.IsNaN(valor) || valor <= 0 || valor > maximo)
                throw new ArgumentOutOfRangeException(campo, $"'{campo}' debe ser mayor que 0 y menor o igual que {maximo}.");
            return valor;
        }
    }
}
