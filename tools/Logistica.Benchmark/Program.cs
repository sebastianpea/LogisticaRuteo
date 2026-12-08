using System;
using System.IO;
using System.Threading;
using Logistica.Servicios;

// Banco de pruebas en consola: genera 10k / 50k / 100k pedidos, mide ordenamientos, búsquedas y estructuras,
// muestra cada resultado en cuanto termina y guarda CSV y tablas comparativas para las gráficas del reporte.
// Uso: dotnet run -c Release --project tools/Logistica.Benchmark [carpetaSalida] [--sin-insercion]

string carpeta = "resultados";
bool insercion = true;
foreach (var a in args)
{
    if (a == "--sin-insercion") insercion = false;
    else carpeta = a;
}
Directory.CreateDirectory(carpeta);

try
{
    string? config = ServicioConfiguracion.CargarYAplicar();
    Console.WriteLine(config == null ? "Configuración: valores por omisión." : $"Configuración: {config}");
}
catch (Exception ex) when (ex is ArgumentException || ex is System.Text.Json.JsonException)
{
    Console.WriteLine("Configuración inválida, se usan los valores por omisión: " + ex.Message);
}

var banco = new BancoPruebas { IncluirInsercion = insercion };
int ultimoPorcentaje = -1;
banco.Avance += p =>
{
    int pct = (int)p.Porcentaje;
    if (pct == ultimoPorcentaje) return;
    ultimoPorcentaje = pct;
    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {pct,3}%  {p.Mensaje}");
};
banco.ResultadoListo += r =>
    Console.WriteLine($"           → {r.Prueba,-12} {r.Algoritmo,-18} {r.Criterio,-14} n={r.N,9:N0}  {r.TiempoMs,10:0.000} ms   mem.aux {ResumenBanco.FormatoBytes(r.BytesAuxiliares > 0 ? r.BytesAuxiliares : r.Bytes),10}");

Console.WriteLine($"Equipo: {Environment.ProcessorCount} núcleos · {Environment.OSVersion} · .NET {Environment.Version}");
Console.WriteLine($"Tamaños: {string.Join(", ", banco.Tamanos)} · repeticiones: {banco.Repeticiones} · consultas: {banco.ConsultasPorPrueba}\n");

var todo = banco.Ejecutar(ordenamientos: true, busquedas: true, estructuras: true);
File.WriteAllText(Path.Combine(carpeta, "benchmark_completo.csv"), BancoPruebas.ACsv(todo));

void Imprimir(TablaResumen t)
{
    Console.WriteLine($"\n== {t.Titulo} ==");
    Console.WriteLine(string.Join(" | ", t.Columnas));
    foreach (var f in t.Filas) Console.WriteLine(string.Join(" | ", f));
}

foreach (var criterio in new[] { "Peso", "CodigoPostal", "Urgencia" })
    Imprimir(ResumenBanco.Comparativa(todo, "Ordenamiento", MetricaBanco.TiempoMs, criterio));
Imprimir(ResumenBanco.Comparativa(todo, "Ordenamiento", MetricaBanco.Comparaciones, "Peso"));
Imprimir(ResumenBanco.Comparativa(todo, "Ordenamiento", MetricaBanco.BytesAuxiliares, "Peso"));
Imprimir(ResumenBanco.TiempoVsEspacio(todo));
Imprimir(ResumenBanco.Comparativa(todo, "Búsqueda", MetricaBanco.TiempoMs));
Imprimir(ResumenBanco.Comparativa(todo, "Búsqueda", MetricaBanco.Comparaciones));
Imprimir(ResumenBanco.Comparativa(todo, "Memoria", MetricaBanco.Bytes));
Imprimir(ResumenBanco.Comparativa(todo, "Estructuras", MetricaBanco.TiempoMs));
Imprimir(ResumenBanco.Comparativa(todo, "Estructuras", MetricaBanco.Bytes));
Imprimir(ResumenBanco.Ganadores(todo));

Console.WriteLine($"\nResultados guardados en: {Path.GetFullPath(carpeta)}");
