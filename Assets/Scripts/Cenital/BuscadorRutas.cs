using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Búsqueda de caminos A* sobre la cuadrícula del mapa (8 direcciones, sin cortar esquinas).
/// Sin paquetes externos. Devuelve puntos del mundo (centros de celda) ya suavizados.
/// </summary>
public static class BuscadorRutas
{
    private class Nodo
    {
        public Vector2Int celda;
        public float g, f;
        public Nodo padre;
        public int indice;   // posición en el montículo (-1 si no está)
    }

    private static readonly Vector2Int[] Vecinos =
    {
        new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
        new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1),
    };

    /// <summary>
    /// Holgura a cada lado de un tramo recto al suavizar la ruta. Es mayor que el radio del cuerpo del
    /// demoledor (0.35), así el tramo nunca roza la esquina de una pared o un objeto.
    /// </summary>
    private const float MargenLateral = 0.42f;

    private static float Octil(Vector2Int a, Vector2Int b)
    {
        float dx = Mathf.Abs(a.x - b.x), dy = Mathf.Abs(a.y - b.y);
        return (dx + dy) + (1.41421356f - 2f) * Mathf.Min(dx, dy);
    }

    // Memoria reutilizada entre búsquedas (antes cada búsqueda creaba listas, diccionarios y un objeto por celda:
    // basura de memoria y tirones en el celular cuando varios villanos buscaban camino a la vez).
    private static readonly List<Nodo> monticulo = new List<Nodo>();
    private static readonly Dictionary<Vector2Int, Nodo> vistos = new Dictionary<Vector2Int, Nodo>();
    private static readonly HashSet<Vector2Int> cerrados = new HashSet<Vector2Int>();
    private static readonly List<Nodo> reserva = new List<Nodo>();
    private static int usados;

    private static Nodo NuevoNodo(Vector2Int celda, float g, float f, Nodo padre)
    {
        Nodo n;
        if (usados < reserva.Count) n = reserva[usados];
        else { n = new Nodo(); reserva.Add(n); }
        usados++;
        n.celda = celda; n.g = g; n.f = f; n.padre = padre; n.indice = -1;
        return n;
    }

    // Montículo binario por f: sacar el mejor cuesta log(n) en vez de recorrer toda la lista.
    private static void Subir(int i)
    {
        Nodo n = monticulo[i];
        while (i > 0)
        {
            int p = (i - 1) >> 1;
            if (monticulo[p].f <= n.f) break;
            monticulo[i] = monticulo[p]; monticulo[i].indice = i;
            i = p;
        }
        monticulo[i] = n; n.indice = i;
    }

    private static void Bajar(int i)
    {
        int cuenta = monticulo.Count;
        Nodo n = monticulo[i];
        while (true)
        {
            int h = 2 * i + 1;
            if (h >= cuenta) break;
            if (h + 1 < cuenta && monticulo[h + 1].f < monticulo[h].f) h++;
            if (monticulo[h].f >= n.f) break;
            monticulo[i] = monticulo[h]; monticulo[i].indice = i;
            i = h;
        }
        monticulo[i] = n; n.indice = i;
    }

    private static Nodo SacarMejor()
    {
        Nodo mejor = monticulo[0];
        int ultimo = monticulo.Count - 1;
        monticulo[0] = monticulo[ultimo];
        monticulo.RemoveAt(ultimo);
        if (monticulo.Count > 0) { monticulo[0].indice = 0; Bajar(0); }
        mejor.indice = -1;
        return mejor;
    }

    /// <summary>Camino de 'desde' a 'hasta', o null si no hay.</summary>
    public static List<Vector2> Buscar(MapaCenital mapa, Vector2 desde, Vector2 hasta)
    {
        Vector2Int inicio, meta;
        if (!mapa.CeldaTransitableCercana(desde, out inicio)) return null;
        if (!mapa.CeldaTransitableCercana(hasta, out meta)) return null;

        monticulo.Clear();
        vistos.Clear();
        cerrados.Clear();
        usados = 0;

        Nodo n0 = NuevoNodo(inicio, 0f, Octil(inicio, meta), null);
        monticulo.Add(n0);
        Subir(0);
        vistos[inicio] = n0;

        Nodo final = null;
        while (monticulo.Count > 0)
        {
            Nodo actual = SacarMejor();
            if (actual.celda == meta) { final = actual; break; }
            cerrados.Add(actual.celda);

            for (int k = 0; k < Vecinos.Length; k++)
            {
                Vector2Int d = Vecinos[k];
                Vector2Int vecina = actual.celda + d;
                if (cerrados.Contains(vecina) || !mapa.EsTransitable(vecina)) continue;

                bool diagonal = d.x != 0 && d.y != 0;
                if (diagonal && (!mapa.EsTransitable(actual.celda + new Vector2Int(d.x, 0)) ||
                                 !mapa.EsTransitable(actual.celda + new Vector2Int(0, d.y)))) continue;

                float g = actual.g + (diagonal ? 1.41421356f : 1f);
                Nodo existente;
                if (vistos.TryGetValue(vecina, out existente))
                {
                    if (g >= existente.g) continue;
                    existente.g = g;
                    existente.f = g + Octil(vecina, meta);
                    existente.padre = actual;
                    if (existente.indice >= 0) Subir(existente.indice);
                    else { monticulo.Add(existente); Subir(monticulo.Count - 1); }
                }
                else
                {
                    Nodo nuevo = NuevoNodo(vecina, g, g + Octil(vecina, meta), actual);
                    vistos[vecina] = nuevo;
                    monticulo.Add(nuevo);
                    Subir(monticulo.Count - 1);
                }
            }
        }
        if (final == null) return null;

        List<Vector2> puntos = new List<Vector2>();
        for (Nodo n = final; n != null; n = n.padre) puntos.Add(mapa.CentroDe(n.celda));
        puntos.Reverse();
        return Suavizar(mapa, puntos);
    }

    /// <summary>Quita puntos intermedios cuando hay línea recta libre.</summary>
    private static List<Vector2> Suavizar(MapaCenital mapa, List<Vector2> ruta)
    {
        if (ruta.Count <= 2) return ruta;
        List<Vector2> res = new List<Vector2> { ruta[0] };
        int ancla = 0;
        while (ancla < ruta.Count - 1)
        {
            int lejos = ancla + 1;
            for (int i = ruta.Count - 1; i > ancla + 1; i--)
            {
                if (mapa.LineaLibre(ruta[ancla], ruta[i], MargenLateral)) { lejos = i; break; }
            }
            res.Add(ruta[lejos]);
            ancla = lejos;
        }
        return res;
    }
}
