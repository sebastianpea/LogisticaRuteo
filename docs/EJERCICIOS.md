# Ejercicios de Sebastián (Integrante A: red y rutas)

Cuatro mejoras reales al sistema, dentro de tu parte. Cada una tiene en el código un `TODO` con pistas. Para verlos todos en Visual Studio: **Ver → Lista de tareas** (Ctrl + \, T).

Al abrir el proyecto, **5 pruebas aparecen en rojo** (CP-63 a CP-67). Es a propósito: son las de los ejercicios 1 y 2 y se ponen en verde cuando tu código está bien. Las otras 62 deben seguir en verde.

| # | Qué haces | Archivo | Dificultad | Cómo sabes que quedó |
|---|---|---|---|---|
| 1 | `ContarComponentesConexas()`: cuántas "islas" tiene la red (BFS) | `src/Logistica.Estructuras/NoLineales/GrafoPonderado.cs` | Media | CP-63, CP-64 y CP-65 en verde |
| 2 | `DomicilioMasLejano(origenId)`: el cliente con la entrega más lejana (usa Dijkstra) | `src/Logistica.Servicios/Modulos/ServicioRuteo.cs` | Media | CP-66 y CP-67 en verde |
| 3 | Medir con `Stopwatch` cuánto tarda Dijkstra y mostrarlo en pantalla | `src/Logistica.UI/Vistas/UcRutas.cs` → `Calcular()` | Fácil | Al calcular una ruta aparece "Dijkstra: 0.0xx ms" |
| 4 | Botón "Análisis de la red" que use los ejercicios 1 y 2 | `src/Logistica.UI/Vistas/UcRutas.cs` | Fácil-media | Al pulsarlo dice "2 componentes" y "D-11 a 13.9 km" (desde ALM-01) |

## Orden recomendado

**3 → 1 → 2 → 4.** El 3 es para calentar, y el 4 necesita que el 1 y el 2 ya funcionen.

## Cómo trabajar

1. Lee el `TODO` y sus pistas.
2. Programa el método y compila (Ctrl + Mayús + B).
3. Corre las pruebas: **Prueba → Ejecutar todas las pruebas**.
4. Si una prueba falla, haz doble clic en ella: el mensaje dice qué valor esperaba y cuál obtuvo.
5. Si te atoras, pregúntale a Claude por una **pista**, no por la solución.

## Para el video y el reporte

- **Ejercicio 1:** en el video puedes explicar *"la red tiene 2 componentes conexas; por eso el Rancho El Mirador sale con distancia infinita en Dijkstra"*.
- **Ejercicio 2:** responde una pregunta de negocio: qué cliente tiene el peor tiempo de entrega.
- **Ejercicio 3:** da un dato empírico más para la sección de rendimiento.
- **Al terminar:** el total de pruebas sube de 62 a **67**. Puedes actualizar ese número en el reporte (sección 2.8) y en el README.
- **Commits:** súbelos con mensajes como `Ejercicio 1: conteo de componentes conexas con BFS`.
