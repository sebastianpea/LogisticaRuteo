using System;

namespace Logistica.Estructuras
{
    /// <summary>Contrato de una función de dispersión: convierte una clave en un entero no negativo.</summary>
    public interface IFuncionHash<in TClave>
    {
        uint Calcular(TClave clave);
    }

    /// <summary>
    /// Función hash FNV-1a de 32 bits para cadenas (Fowler–Noll–Vo).
    /// Recorre cada carácter: hash = (hash XOR carácter) × primo FNV.
    /// Distribuye bien claves parecidas como "CZL-000123" y "CZL-000124", que difieren en un solo carácter.
    /// </summary>
    public sealed class FuncionHashFnv1a : IFuncionHash<string>
    {
        private const uint DesplazamientoFnv = 2166136261;
        private const uint PrimoFnv = 16777619;

        public uint Calcular(string clave)
        {
            if (clave == null) throw new ArgumentNullException(nameof(clave));
            uint hash = DesplazamientoFnv;
            for (int i = 0; i < clave.Length; i++)
            {
                hash ^= clave[i];
                hash = unchecked(hash * PrimoFnv);
            }
            return hash;
        }
    }

    /// <summary>
    /// Método multiplicativo de Knuth para enteros: h(k) = k × 2654435761 (mod 2^32).
    /// 2654435761 ≈ 2^32 / φ (proporción áurea), lo que reparte bien claves consecutivas.
    /// </summary>
    public sealed class FuncionHashEntero : IFuncionHash<int>
    {
        public uint Calcular(int clave) => unchecked((uint)clave * 2654435761u);
    }

    /// <summary>
    /// Función hash pésima a propósito (todo cae en la misma cubeta). Solo se usa en pruebas
    /// para forzar colisiones y comprobar que la resolución por encadenamiento funciona.
    /// </summary>
    public sealed class FuncionHashConstante<TClave> : IFuncionHash<TClave>
    {
        public uint Calcular(TClave clave) => 7;
    }
}
