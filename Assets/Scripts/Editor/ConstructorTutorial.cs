using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Arma el escenario del TUTORIAL: "CAMPO DE PRÁCTICA", un nivel aparte con 4 estaciones en fila, separadas por puertas
/// con cinta de obra que se abren al cumplir cada lección (1 muévete, 2 repara, 3 poderes y datos, 4 la arena del demoledor
/// con la salida por el ascensor). Usa las piezas de la planta baja. Crea la definición en Assets/Resources/Tutorial y su
/// prefab Mapa_Piso8 con ConstructorPisoDesdeMapa. Se arma solo al abrir Unity (si falta) y antes de construir el PC y el APK.
/// TutorialGuiado lo juega (PisoCenital.ElegirPiso cambia el mapa de la escena por este cuando GameSession.Tutorial).
/// </summary>
[InitializeOnLoad]
public static class ConstructorTutorial
{
    private const string Carpeta = "Assets/Resources/Tutorial";
    private const string RutaDef = Carpeta + "/DefinicionTutorial.asset";
    private const int Numero = 8;

    // 47 x 11. Puertas (/) en x = 10, 19 y 29 (y = 5 y 6). Ventanal del demoledor (VV) arriba de la arena; ascensor (A) a la derecha.
    public const string Mapa =
        "#####################################VV########\n" +
        "#p:::::::p#oo____oo#p.......p#H;;;;;;;;;;;;;;H#\n" +
        "#:::::::::#________#.........#;;;;;;;;;;;;;;;;#\n" +
        "#:k:::::k:#___DD___#...P.....#;;K;;;;;;;;;;K;;#\n" +
        "#:::::::::/________/........./;;;;;;;;;;;;;;;;A\n" +
        "#:J:::::::/________/........./;;;;;;;;;;;;;;;;A\n" +
        "#:::::::::#________#......?..#;;;;;;;EE;;;;;;;#\n" +
        "#:k:::::k:#________#.........#;;G;;;;EE;;;;G;;#\n" +
        "#:::::::::#________#.........#;;;;;;;;;;;;;;;;#\n" +
        "#p:::::::p#o______o#p.......p#H;;;;;;;;;;;;;;H#\n" +
        "###############################################";

    static ConstructorTutorial()
    {
        EditorApplication.delayCall += () =>
        {
            if (Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) return;
            if (!Existe()) { try { Construir(); } catch (Exception e) { Debug.LogWarning("[Tutorial] " + e.Message); } }
        };
    }

    public static bool Existe()
    {
        DefinicionPiso d = AssetDatabase.LoadAssetAtPath<DefinicionPiso>(RutaDef);
        return d != null && d.prefabMapa != null && d.mapa == Mapa;
    }

    /// <summary>Lo llama ConstructorBuilds antes de construir: arma el escenario si falta.</summary>
    public static void Asegurar(System.Text.StringBuilder log)
    {
        if (Existe()) return;
        bool ok = false;
        try { ok = Construir(); } catch (Exception e) { log.AppendLine("Tutorial: " + e.Message); }
        log.AppendLine(ok ? "Tutorial: escenario armado" : "Tutorial: NO se pudo armar el escenario");
    }

    [MenuItem("REPARALOFRANZ/Construir escenario del Tutorial")]
    public static bool Construir()
    {
        DefinicionPiso baseDef = AssetDatabase.LoadAssetAtPath<DefinicionPiso>("Assets/Data/Pisos/Piso0_PlantaBaja.asset");
        if (baseDef == null) { Debug.LogError("[Tutorial] Falta Assets/Data/Pisos/Piso0_PlantaBaja.asset"); return false; }

        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder(Carpeta)) AssetDatabase.CreateFolder("Assets/Resources", "Tutorial");

        DefinicionPiso def = AssetDatabase.LoadAssetAtPath<DefinicionPiso>(RutaDef);
        bool nueva = def == null;
        if (nueva) def = ScriptableObject.CreateInstance<DefinicionPiso>();
        GameObject prefabPrevio = def.prefabMapa;
        EditorUtility.CopySerialized(baseDef, def);
        def.name = "DefinicionTutorial";

        def.numero = Numero;
        def.nombre = "Campo de práctica";
        def.nombreArea = "TUTORIAL: CAMPO DE PRÁCTICA";
        def.carrera = "";
        def.nombreEscena = "";
        def.escenaSiguiente = "";
        def.mapa = Mapa;
        def.tamanoMapa = new Vector2Int(47, 11);
        def.puntosInfo = new[]
        {
            new PuntoInfoPiso
            {
                nombre = "Dato del tutorial",
                posicion = new Vector2(26.5f, 4.5f),
                area = "TUTORIAL",
                texto = "En cada piso hay puntos \"?\" con datos de la U: carreras, servicios y lugares del campus.",
                consejo = "Consejo: lee todos los \"?\" de un piso para ganar su tercera estrella."
            }
        };
        def.datosReserva = new PuntoInfoPiso[0];
        def.pasosTutorial = new PasoTutorial[0];
        def.mostrarFichaAlEmpezar = false;
        def.prefabMapa = prefabPrevio != null && AssetDatabase.GetAssetPath(prefabPrevio).Contains("Mapa_Piso" + Numero) ? prefabPrevio : null;
        def.fichaTitulo = "TUTORIAL";
        def.fichaDescripcion = "Aprende a jugar paso a paso.";

        // Un demoledor de práctica: más lento, sin lluvia de escombros y sin poderes al azar (el tutorial los pone).
        def.energiaInicial = 100f;
        def.energiaPorReparacion = 8f;
        def.ritmoDemoledor = 0.6f;
        def.ultiActiva = false;
        def.intervaloLanzamiento = 12f;
        def.proporcionLanzamiento = 0.1f;
        def.lanzarAlJugador = 0.2f;
        def.intervaloPoderes = 9999f;
        def.maxPoderesEnPiso = 1;
        def.limiteDerrumbe = 1f;
        def.mostrarNPC = false;

        // Leyenda: la de la planta baja.
        List<EntradaLeyenda> leyenda = new List<EntradaLeyenda>();
        foreach (EntradaLeyenda e in baseDef.leyenda) if (e != null) leyenda.Add(Clonar(e, e.caracter));
        def.leyenda = leyenda.ToArray();

        // Carteles de cada estación, en la pared de arriba.
        def.piezasExtra = new[]
        {
            Cartel(2, 7, "1. MUÉVETE"),
            Cartel(12, 6, "2. REPARA"),
            Cartel(21, 7, "3. PODERES Y DATOS"),
            Cartel(30, 6, "4. ¡EL DEMOLEDOR!"),
            Cartel(41, 4, "SALIDA"),
        };

        if (nueva) AssetDatabase.CreateAsset(def, RutaDef);
        EditorUtility.SetDirty(def);
        AssetDatabase.SaveAssets();

        bool ok = ConstructorPisoDesdeMapa.Construir(def);
        EditorUtility.SetDirty(def);
        AssetDatabase.SaveAssets();
        Debug.Log(ok ? "[Tutorial] Escenario CAMPO DE PRÁCTICA armado." : "[Tutorial] No se pudo armar el escenario (revisa los errores de [Mapa]).");
        return ok;
    }

    private static PiezaExtra Cartel(int x, int ancho, string texto)
    {
        PiezaExtra p = new PiezaExtra();
        p.caracter = "8";
        p.posicion = new Vector2Int(x, 10);
        p.tamano = new Vector2Int(ancho, 1);
        p.texto = texto;
        p.enPared = true;
        p.encima = false;
        return p;
    }

    private static EntradaLeyenda Clonar(EntradaLeyenda o, string letra)
    {
        EntradaLeyenda c = new EntradaLeyenda();
        foreach (FieldInfo f in typeof(EntradaLeyenda).GetFields(BindingFlags.Public | BindingFlags.Instance)) f.SetValue(c, f.GetValue(o));
        c.caracter = letra;
        return c;
    }
}
