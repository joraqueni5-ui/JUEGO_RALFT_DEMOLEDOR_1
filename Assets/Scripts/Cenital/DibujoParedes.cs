using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;

/// <summary>
/// Dibuja las paredes CON VOLUMEN (vista 3/4): tapa clara con contorno, cara frontal de ladrillos y sombra; las puertas con
/// jambas de madera, umbral y la hoja abierta (ver "paredes con volumen" más abajo). Las barandas siguen siendo franjas
/// delgadas. Antes: dibuja las paredes como franjas delgadas. Cada pared sigue ocupando su baldosa entera para las colisiones y
/// el A*, pero se pinta como una franja de unos 10 px (de 32) centrada en la baldosa y siguiendo la dirección
/// del muro; el resto de la baldosa muestra el suelo de cada lado (se copia del suelo vecino). En el borde
/// exterior del mapa la franja va pegada al lado interior y lo de afuera es oscuro. Las puertas son huecos con
/// un marco fino. Se calcula al empezar el piso a partir de los Tilemaps, así que sigue valiendo si el equipo
/// repinta el mapa a mano.
/// </summary>
public class DibujoParedes
{
    private enum Vecino { Fuera, Suelo, Pared, Puerta }

    private const int Lado = 32;

    private Tilemap suelo, paredes;
    private HashSet<Vector2Int> huecos = new HashSet<Vector2Int>();
    private HashSet<Vector2Int> puertas = new HashSet<Vector2Int>();
    private HashSet<Vector2Int> barandas = new HashSet<Vector2Int>();
    private Color colorPared = new Color(0.34f, 0.35f, 0.42f);
    private Color colorMarco = new Color(0.45f, 0.30f, 0.18f);
    private Color colorExterior = new Color(0.07f, 0.07f, 0.1f);
    private int grosor = 10;
    private Sprite texturaPared, marcoPuerta;
    private readonly List<Object> creados = new List<Object>();
    private GameObject raiz;

    /// <param name="huecos">Celdas del muro ocupadas por la entrada o el ascensor (cuentan como pared para continuar la franja).</param>
    public DibujoParedes(Tilemap suelo, Tilemap paredes, IEnumerable<Vector2Int> huecos, IEnumerable<Vector2Int> puertas, DefinicionPiso def, IEnumerable<Vector2Int> barandas = null)
    {
        this.suelo = suelo;
        this.paredes = paredes;
        if (huecos != null) this.huecos = new HashSet<Vector2Int>(huecos);
        if (puertas != null) this.puertas = new HashSet<Vector2Int>(puertas);
        if (barandas != null) this.barandas = new HashSet<Vector2Int>(barandas);
        if (def != null)
        {
            colorPared = def.colorPared;
            colorMarco = def.colorMarcoPuerta;
            colorExterior = def.colorExterior;
            grosor = Mathf.Clamp(def.grosorPared, 4, 20);
            if (Legible(def.texturaPared)) texturaPared = def.texturaPared;
            if (Legible(def.spriteMarcoPuerta)) marcoPuerta = def.spriteMarcoPuerta;
        }
    }

    /// <summary>El sprite se puede muestrear (su textura está marcada como legible).</summary>
    private static bool Legible(Sprite s)
    {
        if (s == null || s.texture == null) return false;
        if (!s.texture.isReadable)
        {
            Debug.LogWarning("[Paredes] El sprite '" + s.name + "' no es legible (Read/Write): se usa el color liso.");
            return false;
        }
        return true;
    }

    /// <summary>Píxel (0 a 31) de un sprite de 32 x 32 px.</summary>
    private static Color Muestra(Sprite s, int px, int py)
    {
        Rect r = s.textureRect;
        int tx = (int)r.x + Mathf.Clamp(px, 0, (int)r.width - 1);
        int ty = (int)r.y + Mathf.Clamp(py, 0, (int)r.height - 1);
        return s.texture.GetPixel(tx, ty);
    }

    // ------------------------------------------------------------ clasificación de celdas
    private Vecino Tipo(int x, int y)
    {
        Vector2Int c = new Vector2Int(x, y);
        if (puertas.Contains(c)) return Vecino.Puerta;
        if (huecos.Contains(c)) return Vecino.Pared;
        Vector3Int c3 = new Vector3Int(x, y, 0);
        if (paredes != null && paredes.HasTile(c3)) return Vecino.Pared;
        if (suelo != null && suelo.HasTile(c3)) return Vecino.Suelo;
        return Vecino.Fuera;
    }

    private static bool Continua(Vecino v) { return v == Vecino.Pared || v == Vecino.Puerta; }

    /// <summary>Rango de columnas y filas (de la baldosa de 32 x 32) que ocupa la franja de una pared.</summary>
    private void Geometria(int x, int y, out int c0, out int c1, out int r0, out int r1)
    {
        bool nFuera = Tipo(x, y + 1) == Vecino.Fuera, sFuera = Tipo(x, y - 1) == Vecino.Fuera;
        bool wFuera = Tipo(x - 1, y) == Vecino.Fuera, eFuera = Tipo(x + 1, y) == Vecino.Fuera;
        int centro = (Lado - grosor) / 2;

        if (nFuera && !sFuera) { r0 = 0; r1 = grosor - 1; }
        else if (sFuera && !nFuera) { r0 = Lado - grosor; r1 = Lado - 1; }
        else { r0 = centro; r1 = centro + grosor - 1; }

        if (wFuera && !eFuera) { c0 = Lado - grosor; c1 = Lado - 1; }
        else if (eFuera && !wFuera) { c0 = 0; c1 = grosor - 1; }
        else { c0 = centro; c1 = centro + grosor - 1; }
    }

    /// <summary>Zona del mundo que cubre una pared (tapa y cara frontal), para piezas pegadas al muro como una ventana.</summary>
    public Rect FranjaDe(Vector2Int celda)
    {
        bool horizontal = Continua(Tipo(celda.x - 1, celda.y)) || Continua(Tipo(celda.x + 1, celda.y));
        bool vertical = Continua(Tipo(celda.x, celda.y - 1)) || Continua(Tipo(celda.x, celda.y + 1));
        float u = 1f / Lado;
        if (barandas.Contains(celda))
        {
            int c0, c1, r0, r1;
            Geometria(celda.x, celda.y, out c0, out c1, out r0, out r1);
            if (horizontal || !vertical) return new Rect(celda.x, celda.y + r0 * u, 1f, (r1 - r0 + 1) * u);
            return new Rect(celda.x + c0 * u, celda.y, (c1 - c0 + 1) * u, 1f);
        }
        if (horizontal || !vertical) return new Rect(celda.x, celda.y + (Tapa0 - Cara) * u, 1f, (Tapa1 - (Tapa0 - Cara) + 1) * u);
        return new Rect(celda.x + Col0 * u, celda.y, Grueso * u, 1f);
    }

    // ------------------------------------------------------------ dibujo
    /// <summary>Una textura de 32 x 32 del dibujo: una pared, una puerta o un trozo de la hoja de una puerta (encima).</summary>
    private struct Pieza
    {
        public Vector2Int celda;
        public Texture2D textura;
        public bool hoja;
        public Pieza(Vector2Int c, Texture2D t, bool h) { celda = c; textura = t; hoja = h; }
    }

    /// <summary>Texturas de cada pared, puerta y hoja de puerta del mapa (y el rango de celdas que se recorrió).</summary>
    private List<Pieza> GenerarCeldas(out BoundsInt area)
    {
        List<Pieza> lista = new List<Pieza>();
        mascaras.Clear();
        clases.Clear();
        area = suelo != null ? suelo.cellBounds : new BoundsInt();
        if (suelo == null) return lista;
        if (paredes != null) { paredes.CompressBounds(); area = Union(area, paredes.cellBounds); }
        PrepararColores();

        for (int y = area.yMin - 1; y <= area.yMax; y++)
        {
            for (int x = area.xMin - 1; x <= area.xMax; x++)
            {
                Vector2Int c = new Vector2Int(x, y);
                Texture2D t = null;
                if (puertas.Contains(c))
                {
                    t = TexturaPuerta(x, y);
                    Hojas(x, y, lista);
                }
                else if (paredes != null && paredes.HasTile(new Vector3Int(x, y, 0)) && !huecos.Contains(c))
                    t = barandas.Contains(c) ? TexturaPared(x, y) : TexturaRelieve(x, y);
                if (t == null) continue;
                t.filterMode = FilterMode.Point;
                t.Apply();
                lista.Add(new Pieza(c, t, false));
            }
        }
        mascaras.Clear();
        clases.Clear();
        return lista;
    }

    public void Dibujar(Transform padre)
    {
        Limpiar();
        raiz = new GameObject("ParedesDelgadas");
        raiz.transform.SetParent(padre, false);

        if (paredes != null)
        {
            TilemapRenderer tr = paredes.GetComponent<TilemapRenderer>();
            if (tr != null) tr.enabled = false;   // las baldosas quedan solo para el collider
        }
        if (suelo == null) return;

        BoundsInt area;
        foreach (Pieza p in GenerarCeldas(out area))
        {
            Vector2Int c = p.celda;
            Sprite s = Sprite.Create(p.textura, new Rect(0, 0, Lado, Lado), new Vector2(0.5f, 0.5f), Lado);
            creados.Add(p.textura);
            creados.Add(s);

            GameObject g = new GameObject(p.hoja ? "HojaPuerta" : puertas.Contains(c) ? "Puerta" : "Pared");
            g.transform.SetParent(raiz.transform, false);
            g.transform.position = new Vector3(c.x + 0.5f, c.y + 0.5f, 0f);
            SpriteRenderer sr = g.AddComponent<SpriteRenderer>();
            sr.sprite = s;
            sr.sortingOrder = p.hoja ? -148 : puertas.Contains(c) ? -149 : -150;
        }
    }

    /// <summary>
    /// Al jugar: todas las paredes, puertas y hojas en UNA sola textura y un solo sprite (una llamada de dibujo en vez de
    /// cientos). La copia en memoria de la CPU se libera al subirla a la GPU.
    /// </summary>
    public void DibujarUnido(Transform padre)
    {
        Limpiar();
        if (paredes != null)
        {
            TilemapRenderer tr = paredes.GetComponent<TilemapRenderer>();
            if (tr != null) tr.enabled = false;   // las baldosas quedan solo para el collider
        }
        if (suelo == null) return;
        Vector2Int origen;
        Texture2D t = Componer(out origen);
        RellenarSueloBajoParedes();
        if (t == null) return;
        t.wrapMode = TextureWrapMode.Clamp;
        t.Apply(false, true);
        raiz = new GameObject("ParedesDelgadas");
        raiz.transform.SetParent(padre, false);
        raiz.transform.position = new Vector3(origen.x, origen.y, 0f);
        Sprite s = Sprite.Create(t, new Rect(0, 0, t.width, t.height), Vector2.zero, Lado, 0, SpriteMeshType.FullRect);
        creados.Add(t);
        creados.Add(s);
        SpriteRenderer sr = raiz.AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.sortingOrder = -150;
    }

    /// <summary>
    /// Compone todas las paredes y puertas en UNA sola textura (transparente donde no hay nada). La usa el editor para
    /// guardar las paredes ya dibujadas en la escena. 'origen' es la celda de la esquina inferior izquierda.
    /// </summary>
    public Texture2D Componer(out Vector2Int origen)
    {
        BoundsInt area;
        List<Pieza> celdas = GenerarCeldas(out area);
        origen = new Vector2Int(area.xMin - 2, area.yMin - 2);
        int columnas = area.xMax - area.xMin + 4, filas = area.yMax - area.yMin + 4;
        if (celdas.Count == 0 || columnas <= 0 || filas <= 0) return null;

        Texture2D total = new Texture2D(columnas * Lado, filas * Lado, TextureFormat.RGBA32, false);
        Color[] vacio = new Color[total.width * total.height];
        total.SetPixels(vacio);
        // Primero paredes y puertas; después, encima, las hojas de las puertas (con transparencia).
        for (int pasada = 0; pasada < 2; pasada++)
        {
            foreach (Pieza p in celdas)
            {
                if (p.hoja != (pasada == 1)) continue;
                int ox = (p.celda.x - origen.x) * Lado, oy = (p.celda.y - origen.y) * Lado;
                if (ox < 0 || oy < 0 || ox + Lado > total.width || oy + Lado > total.height) continue;
                if (!p.hoja) total.SetPixels(ox, oy, Lado, Lado, p.textura.GetPixels());
                else
                {
                    Color[] encima = p.textura.GetPixels();
                    Color[] debajo = total.GetPixels(ox, oy, Lado, Lado);
                    for (int i = 0; i < encima.Length; i++)
                    {
                        Color a = encima[i];
                        if (a.a <= 0f) continue;
                        Color b = debajo[i];
                        debajo[i] = new Color(Mathf.Lerp(b.r, a.r, a.a), Mathf.Lerp(b.g, a.g, a.a), Mathf.Lerp(b.b, a.b, a.a), Mathf.Max(b.a, a.a));
                    }
                    total.SetPixels(ox, oy, Lado, Lado, debajo);
                }
            }
        }
        foreach (Pieza p in celdas) Eliminar(p.textura);
        total.filterMode = FilterMode.Point;
        total.Apply();
        return total;
    }

    private static BoundsInt Union(BoundsInt a, BoundsInt b)
    {
        if (a.size.x == 0 || a.size.y == 0) return b;
        if (b.size.x == 0 || b.size.y == 0) return a;
        BoundsInt r = new BoundsInt();
        r.SetMinMax(Vector3Int.Min(a.min, b.min), Vector3Int.Max(a.max, b.max));
        return r;
    }

    public void Limpiar()
    {
        foreach (Object o in creados) Eliminar(o);
        creados.Clear();
        Eliminar(raiz);
        raiz = null;
    }

    private static void Eliminar(Object o)
    {
        if (o == null) return;
        if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
    }

    // ------------------------------------------------------------ texturas
    /// <summary>Franja delgada (se usa para las barandas).</summary>
    private Texture2D TexturaPared(int x, int y)
    {
        int c0, c1, r0, r1;
        Geometria(x, y, out c0, out c1, out r0, out r1);
        bool armE = Continua(Tipo(x + 1, y)), armW = Continua(Tipo(x - 1, y));
        bool armN = Continua(Tipo(x, y + 1)), armS = Continua(Tipo(x, y - 1));

        Texture2D t = new Texture2D(Lado, Lado, TextureFormat.RGBA32, false);
        Color[] px = new Color[Lado * Lado];
        bool[] esPared = new bool[Lado * Lado];
        bool baranda = barandas.Contains(new Vector2Int(x, y));
        bool corrida = armE || armW;

        for (int py = 0; py < Lado; py++)
        {
            for (int pxl = 0; pxl < Lado; pxl++)
            {
                bool enCols = pxl >= c0 && pxl <= c1, enFilas = py >= r0 && py <= r1;
                bool pared = (enCols && enFilas)
                          || (enFilas && pxl > c1 && armE) || (enFilas && pxl < c0 && armW)
                          || (enCols && py > r1 && armN) || (enCols && py < r0 && armS);
                esPared[py * Lado + pxl] = pared;
                if (pared)
                {
                    px[py * Lado + pxl] = baranda ? ColorBaranda(pxl, py, corrida, c0, c1, r0, r1)
                                        : texturaPared != null ? Opaco(Muestra(texturaPared, pxl, py)) : colorPared;
                    continue;
                }

                int hx = pxl < c0 ? -1 : pxl > c1 ? 1 : 0;
                int vy = py < r0 ? -1 : py > r1 ? 1 : 0;
                px[py * Lado + pxl] = ColorDeFondo(x, y, hx, vy, pxl, py);
            }
        }

        // Borde un poco más oscuro donde la franja toca el suelo (la baranda lleva sus propios postes).
        Color borde = new Color(colorPared.r * 0.72f, colorPared.g * 0.72f, colorPared.b * 0.72f, 1f);
        for (int py = 0; py < Lado; py++)
        {
            for (int pxl = 0; pxl < Lado; pxl++)
            {
                if (!esPared[py * Lado + pxl]) continue;
                bool toca = (pxl > 0 && !esPared[py * Lado + pxl - 1]) || (pxl < Lado - 1 && !esPared[py * Lado + pxl + 1]) ||
                            (py > 0 && !esPared[(py - 1) * Lado + pxl]) || (py < Lado - 1 && !esPared[(py + 1) * Lado + pxl]);
                if (toca && !baranda)
                    px[py * Lado + pxl] = texturaPared == null ? borde : new Color(px[py * Lado + pxl].r * 0.45f, px[py * Lado + pxl].g * 0.45f, px[py * Lado + pxl].b * 0.5f, 1f);
            }
        }

        // Con textura (paredes claras): una sombra de 2 px sobre el suelo junto a la pared para que se distinga.
        if (texturaPared != null && !baranda)
        {
            for (int py = 0; py < Lado; py++)
            {
                for (int pxl = 0; pxl < Lado; pxl++)
                {
                    if (esPared[py * Lado + pxl]) continue;
                    bool cerca = false;
                    for (int dy = -2; dy <= 2 && !cerca; dy++)
                    {
                        for (int dx = -2; dx <= 2; dx++)
                        {
                            int nx = pxl + dx, ny = py + dy;
                            if (nx < 0 || ny < 0 || nx >= Lado || ny >= Lado) continue;
                            if (esPared[ny * Lado + nx]) { cerca = true; break; }
                        }
                    }
                    if (cerca) px[py * Lado + pxl] = Sombrear(px[py * Lado + pxl], 0.72f);
                }
            }
        }
        t.SetPixels(px);
        return t;
    }

    private static Color Opaco(Color c) { c.a = 1f; return c; }

    /// <summary>Baranda: pasamanos claro con postes oscuros cada 8 px.</summary>
    private static Color ColorBaranda(int pxl, int py, bool corrida, int c0, int c1, int r0, int r1)
    {
        Color poste = new Color(0.30f, 0.33f, 0.38f), pasamanos = new Color(0.80f, 0.84f, 0.88f);
        int a = corrida ? pxl : py;
        bool borde = corrida ? (py == r0 || py == r1) : (pxl == c0 || pxl == c1);
        return (a % 8 < 2 || borde) ? poste : pasamanos;
    }

    /// <summary>Color de un píxel que no es pared: el suelo del lado al que pertenece, o el exterior oscuro.</summary>
    private Color ColorDeFondo(int x, int y, int hx, int vy, int pxl, int py)
    {
        // Vecinos candidatos en orden: el vertical, el horizontal y el diagonal.
        List<Vector2Int> candidatos = new List<Vector2Int>(3);
        if (vy != 0) candidatos.Add(new Vector2Int(x, y + vy));
        if (hx != 0) candidatos.Add(new Vector2Int(x + hx, y));
        if (hx != 0 && vy != 0) candidatos.Add(new Vector2Int(x + hx, y + vy));

        // Primero un suelo de verdad; una puerta solo si no hay otro (así el borde del hueco no toma el suelo del lado equivocado).
        foreach (Vector2Int v in candidatos)
            if (Tipo(v.x, v.y) == Vecino.Suelo) return MuestraSuelo(v, pxl, py);
        foreach (Vector2Int v in candidatos)
            if (Tipo(v.x, v.y) == Vecino.Puerta) return MuestraSuelo(v, pxl, py);
        return colorExterior;
    }

    /// <summary>
    /// El suelo NO se copia en la textura de la pared: queda transparente y se ve la baldosa de verdad (al jugar se pone una
    /// baldosa de suelo debajo de cada pared, ver RellenarSueloBajoParedes). Antes se copiaba el píxel, pero las texturas del
    /// suelo no son legibles y salía una franja gris lisa pegada a cada muro (un "contorno" falso).
    /// </summary>
    private Color MuestraSuelo(Vector2Int celda, int pxl, int py)
    {
        return Color.clear;
    }

    /// <summary>Oscurece un píxel: si es suelo transparente, una sombra negra semitransparente.</summary>
    private static Color Sombrear(Color c, float k)
    {
        if (c.a < 0.01f) return new Color(0f, 0f, 0f, 1f - k);
        if (c.a < 0.99f) return new Color(c.r * k, c.g * k, c.b * k, Mathf.Max(c.a, 1f - k));
        return Escala(c, k);
    }

    /// <summary>
    /// Al jugar: pone debajo de cada pared la baldosa de suelo de una celda vecina (la de abajo primero), para que los bordes
    /// transparentes del dibujo de la pared muestren suelo de verdad. El suelo no tiene colisión y el mapa ya calculó dónde
    /// se puede caminar (una celda con pared sigue siendo sólida).
    /// </summary>
    public void RellenarSueloBajoParedes()
    {
        if (suelo == null || paredes == null) return;
        TileBase cualquiera = null;
        foreach (Vector3Int c in suelo.cellBounds.allPositionsWithin)
            if (suelo.HasTile(c)) { cualquiera = suelo.GetTile(c); break; }
        Vector3Int[] vecinos =
        {
            new Vector3Int(0, -1, 0), new Vector3Int(0, 1, 0), new Vector3Int(-1, 0, 0), new Vector3Int(1, 0, 0),
            new Vector3Int(-1, -1, 0), new Vector3Int(1, -1, 0), new Vector3Int(-1, 1, 0), new Vector3Int(1, 1, 0)
        };
        List<Vector3Int> celdas = new List<Vector3Int>();
        List<TileBase> baldosas = new List<TileBase>();
        foreach (Vector3Int c in paredes.cellBounds.allPositionsWithin)
        {
            if (!paredes.HasTile(c) || suelo.HasTile(c) || huecos.Contains(new Vector2Int(c.x, c.y))) continue;
            TileBase t = null;
            foreach (Vector3Int d in vecinos)
            {
                Vector3Int v = c + d;
                if (paredes.HasTile(v)) continue;
                t = suelo.GetTile(v);
                if (t != null) break;
            }
            if (t == null) t = cualquiera;
            if (t == null) continue;
            celdas.Add(c);
            baldosas.Add(t);
        }
        if (celdas.Count > 0) suelo.SetTiles(celdas.ToArray(), baldosas.ToArray());
    }

    // ------------------------------------------------------------ paredes con volumen (vista 3/4)
    // Cada pared se dibuja con su TAPA (la parte de arriba del muro, clara y con contorno oscuro) y, debajo, su CARA
    // frontal de ladrillos, más una sombra sobre el suelo. Ocupa casi toda la baldosa (que es sólida entera), así ya no
    // quedan franjas de suelo "falso" donde uno choca contra un muro invisible. Las puertas llevan jambas de madera
    // (tapa y cara), un umbral cálido y la hoja abierta con su arco, para que se distingan de la pared a primera vista.
    private const int Cara = 9;     // alto de la cara frontal (px)
    private const int Jamba = 5;    // ancho de cada jamba de las puertas
    private const int Tapa0 = 13;   // primera fila de la tapa de un muro horizontal
    private const float LargoHoja = 17f;
    private int Grueso { get { return Mathf.Clamp(grosor + 4, 12, 16); } }
    private int Col0 { get { return (Lado - Grueso) / 2; } }
    private int Col1 { get { return Col0 + Grueso - 1; } }
    private int Tapa1 { get { return Tapa0 + Grueso - 1; } }

    private readonly Dictionary<Vector2Int, bool[]> mascaras = new Dictionary<Vector2Int, bool[]>();
    private readonly Dictionary<Vector2Int, byte[]> clases = new Dictionary<Vector2Int, byte[]>();
    private Color tapaMuro, tapaMadera, contornoMuro, contornoMadera, madera;

    private void PrepararColores()
    {
        Color baseMuro = colorPared;
        if (texturaPared != null)
        {
            Color suma = Color.clear;
            for (int py = 0; py < Lado; py += 2)
                for (int px = 0; px < Lado; px += 2) suma += Opaco(Muestra(texturaPared, px, py));
            baseMuro = suma / (Lado * Lado / 4f);
        }
        baseMuro.a = 1f;
        float luz = baseMuro.r * 0.3f + baseMuro.g * 0.59f + baseMuro.b * 0.11f;
        tapaMuro = luz < 0.8f ? Color.Lerp(baseMuro, Color.white, 0.22f) : Escala(baseMuro, 0.97f);
        contornoMuro = Escala(baseMuro, luz < 0.4f ? 0.25f : 0.32f);

        madera = colorMarco;
        if (marcoPuerta != null)
        {
            Color m = Muestra(marcoPuerta, 1, Lado / 2);
            if (m.a > 0.5f) madera = new Color(m.r, m.g, m.b, 1f);
        }
        madera.a = 1f;
        tapaMadera = Color.Lerp(madera, new Color(1f, 0.86f, 0.67f), 0.3f);
        contornoMadera = Escala(madera, 0.38f);
    }

    /// <summary>¿La puerta está en un muro horizontal (se cruza de norte a sur)?</summary>
    private bool PasoVertical(int x, int y)
    {
        bool entreMurosHorizontal = Continua(Tipo(x - 1, y)) && Continua(Tipo(x + 1, y));
        bool entreMurosVertical = Continua(Tipo(x, y - 1)) && Continua(Tipo(x, y + 1));
        return entreMurosHorizontal || !entreMurosVertical;
    }

    /// <summary>Píxeles de TAPA de una celda (pared o jambas de una puerta); null si la celda no se dibuja con volumen.</summary>
    private bool[] Mascara(int x, int y)
    {
        Vector2Int c = new Vector2Int(x, y);
        bool[] m;
        if (mascaras.TryGetValue(c, out m)) return m;
        m = null;
        Vecino t = Tipo(x, y);
        if (t == Vecino.Puerta)
        {
            m = new bool[Lado * Lado];
            if (PasoVertical(x, y))
            {
                bool jA = Tipo(x - 1, y) != Vecino.Puerta, jB = Tipo(x + 1, y) != Vecino.Puerta;
                for (int py = Tapa0; py <= Tapa1; py++)
                    for (int px = 0; px < Lado; px++)
                        if ((jA && px < Jamba) || (jB && px >= Lado - Jamba)) m[py * Lado + px] = true;
            }
            else
            {
                bool jA = Tipo(x, y - 1) != Vecino.Puerta, jB = Tipo(x, y + 1) != Vecino.Puerta;
                for (int py = 0; py < Lado; py++)
                    for (int px = Col0; px <= Col1; px++)
                        if ((jA && py < Jamba) || (jB && py >= Lado - Jamba)) m[py * Lado + px] = true;
            }
        }
        else if (t == Vecino.Pared && !huecos.Contains(c) && !barandas.Contains(c))
        {
            m = new bool[Lado * Lado];
            bool aE = Continua(Tipo(x + 1, y)), aW = Continua(Tipo(x - 1, y));
            bool aN = Continua(Tipo(x, y + 1)), aS = Continua(Tipo(x, y - 1));
            int c0 = Col0, c1 = Col1, r0 = Tapa0, r1 = Tapa1;
            for (int py = 0; py < Lado; py++)
            {
                for (int px = 0; px < Lado; px++)
                {
                    bool enCols = px >= c0 && px <= c1, enFilas = py >= r0 && py <= r1;
                    if ((enCols && enFilas) || (enFilas && px > c1 && aE) || (enFilas && px < c0 && aW) ||
                        (enCols && py > r1 && aN) || (enCols && py < r0 && aS))
                        m[py * Lado + px] = true;
                }
            }
        }
        mascaras[c] = m;
        return m;
    }

    private bool TapaEn(int x, int y, int px, int py)
    {
        while (px < 0) { px += Lado; x--; }
        while (px >= Lado) { px -= Lado; x++; }
        while (py < 0) { py += Lado; y--; }
        while (py >= Lado) { py -= Lado; y++; }
        bool[] m = Mascara(x, y);
        return m != null && m[py * Lado + px];
    }

    /// <summary>Clase de cada píxel de una celda: 0 suelo, 1 tapa, 2 cara frontal (null si la celda no tiene volumen).</summary>
    private byte[] Clases(int x, int y)
    {
        Vector2Int c = new Vector2Int(x, y);
        byte[] k;
        if (clases.TryGetValue(c, out k)) return k;
        bool[] m = Mascara(x, y);
        if (m != null)
        {
            k = new byte[Lado * Lado];
            for (int px = 0; px < Lado; px++)
            {
                for (int py = 0; py < Lado; py++)
                {
                    if (m[py * Lado + px]) { k[py * Lado + px] = 1; continue; }
                    for (int d = 1; d <= Cara; d++)
                        if (TapaEn(x, y, px, py + d)) { k[py * Lado + px] = 2; break; }
                }
            }
        }
        clases[c] = k;
        return k;
    }

    private int ClaseEn(int x, int y, int px, int py)
    {
        while (px < 0) { px += Lado; x--; }
        while (px >= Lado) { px -= Lado; x++; }
        while (py < 0) { py += Lado; y--; }
        while (py >= Lado) { py -= Lado; y++; }
        byte[] k = Clases(x, y);
        return k == null ? 0 : k[py * Lado + px];
    }

    private Texture2D TexturaRelieve(int x, int y) { return Pintar(x, y, false); }

    /// <summary>Puerta: hueco con el suelo de los dos lados, umbral cálido y jambas de madera con volumen.</summary>
    private Texture2D TexturaPuerta(int x, int y) { return Pintar(x, y, true); }

    private Texture2D Pintar(int x, int y, bool puerta)
    {
        Texture2D t = new Texture2D(Lado, Lado, TextureFormat.RGBA32, false);
        Color[] px = new Color[Lado * Lado];
        Color tapa = puerta ? tapaMadera : tapaMuro;
        Color contorno = puerta ? contornoMadera : contornoMuro;
        bool pasoVertical = puerta && PasoVertical(x, y);
        bool jA = true, jB = true;
        if (puerta)
        {
            if (pasoVertical) { jA = Tipo(x - 1, y) != Vecino.Puerta; jB = Tipo(x + 1, y) != Vecino.Puerta; }
            else { jA = Tipo(x, y - 1) != Vecino.Puerta; jB = Tipo(x, y + 1) != Vecino.Puerta; }
        }

        for (int py = 0; py < Lado; py++)
        {
            for (int pxl = 0; pxl < Lado; pxl++)
            {
                int clase = ClaseEn(x, y, pxl, py);
                Color c;
                if (clase == 1)
                {
                    int arriba = ClaseEn(x, y, pxl, py + 1), abajo = ClaseEn(x, y, pxl, py - 1);
                    int izq = ClaseEn(x, y, pxl - 1, py), der = ClaseEn(x, y, pxl + 1, py);
                    if (arriba == 0 || izq == 0 || der == 0 || abajo == 0) c = contorno;
                    else if (abajo == 2) c = Color.Lerp(tapa, Color.white, 0.5f);          // filo de la tapa
                    else if (der != 1 || ClaseEn(x, y, pxl + 2, py) != 1) c = Escala(tapa, 0.88f);
                    else if (arriba != 1 || ClaseEn(x, y, pxl, py + 2) != 1) c = Color.Lerp(tapa, Color.white, 0.35f);
                    else c = tapa;
                }
                else if (clase == 2)
                {
                    int arriba = ClaseEn(x, y, pxl, py + 1), abajo = ClaseEn(x, y, pxl, py - 1);
                    int izq = ClaseEn(x, y, pxl - 1, py), der = ClaseEn(x, y, pxl + 1, py);
                    if (izq == 0 || der == 0 || abajo == 0) c = contorno;
                    else
                    {
                        if (puerta) c = pxl % 5 == 0 ? Escala(madera, 0.6f) : Escala(madera, 0.75f);
                        else if (texturaPared != null) c = Escala(Opaco(Muestra(texturaPared, pxl, py)), 0.8f);
                        else
                        {
                            bool junta = py % 4 == 0 || (pxl + ((py / 4) % 2) * 4) % 8 == 0;
                            c = Escala(colorPared, junta ? 0.66f : 0.78f);
                        }
                        if (arriba == 1) c = Escala(c, 0.7f);    // sombra justo bajo la tapa
                    }
                }
                else
                {
                    bool ignorado;
                    c = puerta ? SueloPuerta(x, y, pxl, py, pasoVertical, jA, jB) : SueloMuro(x, y, pxl, py, out ignorado);
                    bool exterior = !puerta && c == colorExterior;
                    if (!exterior)
                    {
                        if (ClaseEn(x, y, pxl, py + 1) != 0 || ClaseEn(x, y, pxl, py + 2) != 0 || ClaseEn(x, y, pxl, py + 3) != 0)
                            c = Sombrear(c, 0.7f);    // sombra bajo la cara frontal
                        else if (ClaseEn(x, y, pxl - 1, py) != 0 || ClaseEn(x, y, pxl - 2, py) != 0 || ClaseEn(x, y, pxl - 3, py) != 0)
                            c = Sombrear(c, 0.82f);   // sombra a la derecha del muro
                    }
                }
                px[py * Lado + pxl] = c;
            }
        }
        t.SetPixels(px);
        return t;
    }

    /// <summary>Suelo visible en una celda de pared: el del lado al que pertenece el píxel, o el exterior oscuro.</summary>
    private Color SueloMuro(int x, int y, int pxl, int py, out bool exterior)
    {
        int hx = pxl < Col0 ? -1 : pxl > Col1 ? 1 : 0;
        int vy = py < Tapa0 ? -1 : py > Tapa1 ? 1 : 0;
        if (hx == 0 && vy == 0) vy = -1;
        Color c = ColorDeFondo(x, y, hx, vy, pxl, py);
        exterior = c == colorExterior;
        return c;
    }

    /// <summary>Suelo de una puerta: el de cada lado, con un umbral cálido en el hueco.</summary>
    private Color SueloPuerta(int x, int y, int pxl, int py, bool pasoVertical, bool jA, bool jB)
    {
        Vector2Int lado;
        if (pasoVertical) lado = new Vector2Int(x, py >= Lado / 2 ? y + 1 : y - 1);
        else lado = new Vector2Int(pxl >= Lado / 2 ? x + 1 : x - 1, y);
        Vecino tipo = Tipo(lado.x, lado.y);
        Color c = tipo == Vecino.Suelo || tipo == Vecino.Puerta ? MuestraSuelo(lado, pxl, py) : MuestraSuelo(new Vector2Int(x, y), pxl, py);

        bool umbral;
        if (pasoVertical)
            umbral = pxl >= (jA ? Jamba : 0) && pxl <= (jB ? Lado - 1 - Jamba : Lado - 1) && py >= Tapa0 - Cara && py <= Tapa1;
        else
            umbral = pxl >= Col0 && pxl <= Col1 && py >= (jA ? Jamba : 0) && py <= (jB ? Lado - 1 - Jamba : Lado - 1);
        if (umbral) c = c.a < 0.01f ? new Color(0.98f, 0.86f, 0.55f, 0.3f) : Color.Lerp(c, new Color(0.98f, 0.86f, 0.55f), 0.32f);
        return c;
    }

    /// <summary>
    /// La hoja abierta de una puerta (madera con borde oscuro y perilla dorada) y el arco punteado de su recorrido, como en
    /// un plano. Puede salirse de la celda de la puerta: se dibuja en un lienzo de 3 x 3 celdas y cada trozo con algo
    /// pintado se agrega como pieza aparte, encima del suelo.
    /// </summary>
    private void Hojas(int x, int y, List<Pieza> lista)
    {
        bool pasoVertical = PasoVertical(x, y);
        bool jA, jB;
        float hx, hy, cerrada, abierta;
        if (pasoVertical)
        {
            jA = Tipo(x - 1, y) != Vecino.Puerta; jB = Tipo(x + 1, y) != Vecino.Puerta;
            if (!jA && !jB) return;
            bool norte = Tipo(x, y + 1) == Vecino.Suelo || Tipo(x, y - 1) != Vecino.Suelo;
            hx = jA ? Jamba : Lado - Jamba;
            cerrada = jA ? 0f : 180f;
            hy = norte ? Tapa1 + 1 : Tapa0 - Cara;
            abierta = cerrada + (norte ? 1f : -1f) * (jA ? 50f : -50f);
        }
        else
        {
            jA = Tipo(x, y - 1) != Vecino.Puerta; jB = Tipo(x, y + 1) != Vecino.Puerta;
            if (!jA && !jB) return;
            bool este = Tipo(x + 1, y) == Vecino.Suelo || Tipo(x - 1, y) != Vecino.Suelo;
            hy = jA ? Jamba : Lado - Jamba - Cara;
            cerrada = jA ? 90f : -90f;
            hx = este ? Col1 + 1 : Col0;
            float signo = este ? (jA ? -1f : 1f) : (jA ? 1f : -1f);
            abierta = cerrada + signo * 50f;
        }

        const int Lienzo = Lado * 3;
        Color[] lienzo = new Color[Lienzo * Lienzo];
        Color hojaClara = Color.Lerp(madera, new Color(0.9f, 0.7f, 0.47f), 0.25f), borde = Escala(madera, 0.42f);
        Color perilla = new Color(0.95f, 0.78f, 0.25f), punto = new Color(0f, 0f, 0f, 0.35f);
        float ang = abierta * Mathf.Deg2Rad, cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
        float recorrido = Mathf.DeltaAngle(cerrada, abierta);
        int alcance = Mathf.CeilToInt(LargoHoja + 3f);
        int cx0 = Mathf.FloorToInt(hx) + Lado, cy0 = Mathf.FloorToInt(hy) + Lado;
        for (int cy = Mathf.Max(0, cy0 - alcance); cy < Mathf.Min(Lienzo, cy0 + alcance); cy++)
        {
            for (int cx = Mathf.Max(0, cx0 - alcance); cx < Mathf.Min(Lienzo, cx0 + alcance); cx++)
            {
                float dx = cx - Lado + 0.5f - hx, dy = cy - Lado + 0.5f - hy;
                float a = dx * cs + dy * sn;                    // a lo largo de la hoja
                float d = Mathf.Abs(-dx * sn + dy * cs);        // distancia a la hoja
                Color c = Color.clear;
                if (a >= 0f && a <= LargoHoja && d <= 1.2f) c = d < 0.7f ? hojaClara : madera;
                else if (a >= -0.6f && a <= LargoHoja + 0.8f && d <= 2f) c = borde;
                else
                {
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float g = Mathf.DeltaAngle(cerrada, Mathf.Atan2(dy, dx) * Mathf.Rad2Deg);
                    bool dentro = recorrido >= 0f ? g >= 0f && g <= recorrido : g <= 0f && g >= recorrido;
                    if (Mathf.Abs(r - LargoHoja) < 0.55f && dentro && ((cx + cy) & 1) == 0) c = punto;
                }
                if (Mathf.Abs(a - (LargoHoja - 3f)) < 0.8f && d < 0.6f) c = perilla;
                lienzo[cy * Lienzo + cx] = c;
            }
        }

        for (int j = 0; j < 3; j++)
        {
            for (int i = 0; i < 3; i++)
            {
                Color[] trozo = new Color[Lado * Lado];
                bool algo = false;
                for (int py = 0; py < Lado; py++)
                {
                    for (int pxl = 0; pxl < Lado; pxl++)
                    {
                        Color c = lienzo[(j * Lado + py) * Lienzo + i * Lado + pxl];
                        if (c.a > 0f) algo = true;
                        trozo[py * Lado + pxl] = c;
                    }
                }
                if (!algo) continue;
                Texture2D t = new Texture2D(Lado, Lado, TextureFormat.RGBA32, false);
                t.SetPixels(trozo);
                t.filterMode = FilterMode.Point;
                t.wrapMode = TextureWrapMode.Clamp;
                t.Apply();
                lista.Add(new Pieza(new Vector2Int(x + i - 1, y + j - 1), t, true));
            }
        }
    }

    private static Color Escala(Color c, float k) { return new Color(c.r * k, c.g * k, c.b * k, 1f); }
}
