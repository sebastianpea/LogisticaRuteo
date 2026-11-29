using System;

namespace Logistica.Dominio
{
    /// <summary>
    /// Genera números de guía con formato CZL-NNNNNN-D, donde D es un dígito verificador
    /// (suma ponderada de los dígitos, módulo 10). El dígito detecta errores de captura de un carácter.
    /// </summary>
    public class GeneradorGuias
    {
        public const string Prefijo = "CZL";
        private int _consecutivo;

        public GeneradorGuias(int consecutivoInicial = 0)
        {
            if (consecutivoInicial < 0 || consecutivoInicial > 999_998)
                throw new ArgumentOutOfRangeException(nameof(consecutivoInicial));
            _consecutivo = consecutivoInicial;
        }

        public int UltimoConsecutivo => _consecutivo;

        public string Siguiente()
        {
            if (_consecutivo >= 999_999) throw new InvalidOperationException("Se agotó el rango de guías (999,999).");
            _consecutivo++;
            return Formatear(_consecutivo);
        }

        public static string Formatear(int consecutivo)
        {
            string numero = consecutivo.ToString("D6");
            return $"{Prefijo}-{numero}-{DigitoVerificador(numero)}";
        }

        public static bool EsValida(string? guia)
        {
            // Formato esperado: CZL-######-#  (12 caracteres)
            if (guia == null || guia.Length != 12) return false;
            if (!guia.StartsWith(Prefijo + "-", StringComparison.Ordinal) || guia[10] != '-') return false;
            string numero = guia.Substring(4, 6);
            foreach (char c in numero) if (c < '0' || c > '9') return false;
            return guia[11] == (char)('0' + DigitoVerificador(numero));
        }

        private static int DigitoVerificador(string numero)
        {
            int suma = 0;
            for (int i = 0; i < numero.Length; i++)
                suma += (numero[i] - '0') * (i % 2 == 0 ? 3 : 1); // pesos alternos 3,1,3,1… (como en códigos EAN)
            return (10 - suma % 10) % 10;
        }
    }
}
