# Prompt para identificar números mágicos

Un *número mágico* es un literal numérico (o de texto) con significado de negocio que aparece directo en el código
(`if (peso > 70)`, `* 5000`, `0.75`). Debe vivir en **`config/logistica.config.json`** (clase `ConfiguracionSistema`)
o en una constante con nombre.

## Cómo usarlo
1. Abre Claude (o tu asistente) con el repositorio disponible.
2. Pega el prompt de abajo tal cual.
3. Revisa la tabla que devuelve y aplica los cambios por partes (un archivo por commit).

## Prompt

```text
Revisa el código de src/ (C#) y localiza NÚMEROS MÁGICOS: literales numéricos o cadenas con significado de negocio
escritos directamente en la lógica.

Ignora: 0, 1, -1 y 2 usados como índices, contadores, incrementos o para duplicar/dividir;
literales en pruebas (tests/); dimensiones y colores de la interfaz (UI); texto de mensajes.

Para cada hallazgo devuelve una tabla con:
  archivo:línea | literal | qué significa en el negocio | ¿debe ir en configuración o en una constante? | nombre propuesto

Reglas para decidir:
- Regla de negocio que un administrador podría cambiar (pesos máximos, umbrales, velocidades, capacidades, semillas,
  tamaños de prueba) → archivo de configuración (config/logistica.config.json) y propiedad en ConfiguracionSistema.
- Valor técnico fijo de un algoritmo (factor de carga 0.75 de la tabla hash, base FNV) → constante privada con nombre
  y comentario que explique el porqué.
- Unidad física (60 minutos por hora, 1000 metros) → constante con nombre.

Termina con: (1) cuántos hallazgos hay por categoría, (2) los 5 más riesgosos si se cambian en un solo lugar y no en otro
(duplicados del mismo valor en varios archivos), (3) el parche sugerido para el primero.
No modifiques archivos hasta que yo confirme.
```

## Resultado de la última revisión
Los datos de negocio se movieron a `ConfiguracionSistema` (peso y volumen máximos, divisor volumétrico, umbrales de carga
especial, velocidad promedio, distancia máxima de tramo, ocupación recomendada de salida, tamaños del banco de pruebas,
repeticiones, consultas, semilla y capacidad del buffer). Quedan como constantes con nombre los valores técnicos de las
estructuras (factor de carga de la tabla hash, base FNV-1a) y los de dibujo de la interfaz.
