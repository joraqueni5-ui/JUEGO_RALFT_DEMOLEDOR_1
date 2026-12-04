using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Consultas de física 2D sin basura de memoria. Physics2D.RaycastAll / OverlapCircleAll / OverlapBoxAll crean un arreglo
/// nuevo en cada llamada; algunas se hacían en cada cuadro (¿pisa una repisa?, ¿hay pared?) y esa basura provoca pausas
/// del recolector de memoria (tirones) en celulares. Estas devuelven lo mismo (mismas capas y la misma regla de
/// triggers de Physics2D) en listas que se reutilizan: usar el resultado enseguida, antes de otra consulta.
/// </summary>
public static class ConsultasFisica
{
    private static readonly List<RaycastHit2D> rayos = new List<RaycastHit2D>(32);
    private static readonly List<Collider2D> colisiones = new List<Collider2D>(64);

    private static ContactFilter2D Filtro(int capas)
    {
        ContactFilter2D f = new ContactFilter2D();
        f.useLayerMask = true;
        f.layerMask = capas;
        f.useTriggers = Physics2D.queriesHitTriggers;
        return f;
    }

    /// <summary>Como Physics2D.RaycastAll (ordenados por distancia).</summary>
    public static List<RaycastHit2D> Rayo(Vector2 origen, Vector2 direccion, float distancia, int capas)
    {
        rayos.Clear();
        Physics2D.Raycast(origen, direccion, Filtro(capas), rayos, distancia);
        return rayos;
    }

    /// <summary>Como Physics2D.OverlapCircleAll.</summary>
    public static List<Collider2D> Circulo(Vector2 punto, float radio, int capas = Physics2D.DefaultRaycastLayers)
    {
        colisiones.Clear();
        Physics2D.OverlapCircle(punto, radio, Filtro(capas), colisiones);
        return colisiones;
    }

    /// <summary>Como Physics2D.OverlapBoxAll.</summary>
    public static List<Collider2D> Caja(Vector2 centro, Vector2 tamano, float angulo, int capas = Physics2D.DefaultRaycastLayers)
    {
        colisiones.Clear();
        Physics2D.OverlapBox(centro, tamano, angulo, Filtro(capas), colisiones);
        return colisiones;
    }

    /// <summary>Como Physics2D.OverlapPointAll.</summary>
    public static List<Collider2D> Punto(Vector2 punto, int capas = Physics2D.DefaultRaycastLayers)
    {
        colisiones.Clear();
        Physics2D.OverlapPoint(punto, Filtro(capas), colisiones);
        return colisiones;
    }
}
