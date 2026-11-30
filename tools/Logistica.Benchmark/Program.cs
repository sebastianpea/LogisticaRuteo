using System;
using System.IO;
using Logistica.Servicios;

// Banco de pruebas en consola: genera 10k / 50k / 100k pedidos, mide ordenamientos y búsquedas
// y guarda los resultados en CSV para las gráficas del reporte.
// Uso: dotnet run -c Release --project tools/Logistica.Benchmark [carpetaSalida]

string carpeta = args.Length > 0 ? args[0] : "resultados";
Directory.CreateDirectory(carpeta);

var banco = new BancoPruebas();
banco.Progreso += mensaje => Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] {mensaje}");

Console.WriteLine($"Equipo: {Environment.ProcessorCount} núcleos · {Environment.OSVersion} · .NET {Environment.Version}");

var ordenamientos = banco.EjecutarOrdenamientos();
File.WriteAllText(Path.Combine(carpeta, "ordenamientos.csv"), BancoPruebas.ACsv(ordenamientos));

var busquedas = banco.EjecutarBusquedas();
File.WriteAllText(Path.Combine(carpeta, "busquedas.csv"), BancoPruebas.ACsv(busquedas));

Console.WriteLine();
Console.WriteLine($"{"Prueba",-13}{"Algoritmo",-18}{"Criterio",-16}{"N",10}{"ms",12}{"Comparaciones",16}");
foreach (var r in ordenamientos)
    Console.WriteLine($"{r.Prueba,-13}{r.Algoritmo,-18}{r.Criterio,-16}{r.N,10:N0}{r.TiempoMs,12:0.00}{r.Comparaciones,16:N0}");
foreach (var r in busquedas)
    Console.WriteLine($"{r.Prueba,-13}{r.Algoritmo,-18}{r.Criterio,-16}{r.N,10:N0}{r.TiempoMs,12:0.000}{r.Comparaciones,16:0.0}  {r.Bytes:N0} B");

Console.WriteLine($"\nResultados guardados en: {Path.GetFullPath(carpeta)}");
