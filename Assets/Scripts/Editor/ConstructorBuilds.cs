using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Construye el ejecutable de PC y el APK de Android en EjecutableyAPK_H4/Builds (reemplaza los anteriores).
///   - Menú: REPARALOFRANZ → Construir PC y APK (o solo uno).
///   - Automático: si existe EjecutableyAPK_H4/Builds/CONSTRUIR.txt, al abrir/compilar Unity lo borra y construye.
///     (Con "solo_pc" o "solo_apk" dentro del archivo, construye solo ese.)
/// El resultado queda en EjecutableyAPK_H4/Builds/ultimo_build.txt.
/// Con RECONSTRUIR_PISOS.txt también se rehace el "Mapa" de la escena de esos pisos (las escenas de nivel traen su propio mapa).
/// Si Unity ya estaba abierto, el pedido se atiende en la siguiente recompilación (al cambiar cualquier script).
/// </summary>
[InitializeOnLoad]
public static class ConstructorBuilds
{
    private const string Carpeta = "EjecutableyAPK_H4/Builds";
    private const string RutaPc = Carpeta + "/PC/Demoledor Unifranz.exe";
    private const string RutaApk = Carpeta + "/Android/DemoledorUnifranz.apk";
    private const string IdAndroid = "com.reparalofranz.juego";
    private const string Version = "2.0";
    private const int CodigoVersion = 2;
    private const string RutaIcono = "Assets/Icono/icono_app.png";
    private const string RutaLogo = "Assets/Icono/logo_inicio.png";
    private static string Pedido { get { return Path.Combine(Carpeta, "CONSTRUIR.txt"); } }
    private static string Informe { get { return Path.Combine(Carpeta, "ultimo_build.txt"); } }
    /// <summary>Si existe (con los números de piso, por ejemplo "3 4 5"), antes de construir se rearman esos pisos desde su
    /// mapa de texto (ConstructorPisoDesdeMapa) y se borra.</summary>
    private static string PedidoPisos { get { return Path.Combine(Carpeta, "RECONSTRUIR_PISOS.txt"); } }

    private static void ReconstruirPisos(StringBuilder log)
    {
        if (!File.Exists(PedidoPisos)) return;
        string texto = "";
        try { texto = File.ReadAllText(PedidoPisos); } catch { }
        string[] numeros = texto.Split(new[] { ' ', ',', '\n', '\r', '\t' }, StringSplitOptions.RemoveEmptyEntries);
        AssetDatabase.Refresh();
        foreach (string guid in AssetDatabase.FindAssets("t:DefinicionPiso"))
        {
            DefinicionPiso def = AssetDatabase.LoadAssetAtPath<DefinicionPiso>(AssetDatabase.GUIDToAssetPath(guid));
            if (def == null || Array.IndexOf(numeros, def.numero.ToString()) < 0) continue;
            bool ok = false;
            try { ok = ConstructorPisoDesdeMapa.Construir(def); }
            catch (Exception e) { log.AppendLine("Piso " + def.numero + ": " + e.Message); }
            log.AppendLine("Piso " + def.numero + " rearmado desde su mapa: " + (ok ? "OK" : "ERROR"));
        }
        RegenerarEscenasDeNivel(numeros, log);
        try { File.Delete(PedidoPisos); } catch { }
    }

    /// <summary>
    /// Las escenas de Assets/Scenes/Niveles traen su propio "Mapa" armado (no usan el prefab): para que un cambio en el mapa
    /// de texto se vea en el juego, también se rehace el "Mapa" de la escena de esos pisos (lo mismo que "Regenerar mapa de
    /// esta escena", sin preguntar) y se guarda la escena. Si la escena abierta tiene cambios sin guardar no se toca nada.
    /// </summary>
    private static void RegenerarEscenasDeNivel(string[] numeros, StringBuilder log)
    {
        if (numeros == null || numeros.Length == 0) return;
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            if (SceneManager.GetSceneAt(i).isDirty)
            {
                log.AppendLine("Escenas de nivel: hay una escena abierta con cambios sin guardar; NO se regeneraron (guárdala y vuelve a pedirlo).");
                return;
            }
        }
        string original = SceneManager.GetActiveScene().path;
        foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Scenes/Niveles" }))
        {
            string ruta = AssetDatabase.GUIDToAssetPath(guid);
            try
            {
                Scene escena = EditorSceneManager.OpenScene(ruta, OpenSceneMode.Single);
                NivelEscena nivel = UnityEngine.Object.FindAnyObjectByType<NivelEscena>();
                if (nivel == null || nivel.definicion == null || Array.IndexOf(numeros, nivel.definicion.numero.ToString()) < 0) continue;

                var viejos = new System.Collections.Generic.List<GameObject>();
                if (nivel.mapa != null) viejos.Add(nivel.mapa.gameObject);
                foreach (MapaCenital m in UnityEngine.Object.FindObjectsByType<MapaCenital>(FindObjectsInactive.Include))
                    if (m != null && !viejos.Contains(m.gameObject)) viejos.Add(m.gameObject);
                foreach (GameObject g in viejos) UnityEngine.Object.DestroyImmediate(g);

                MapaCenital nuevo = ConstructorPisoDesdeMapa.ConstruirEnEscena(nivel.definicion);
                if (nuevo == null) { log.AppendLine("Escena " + escena.name + ": ERROR al regenerar el mapa"); continue; }
                nivel.mapa = nuevo;
                EditorUtility.SetDirty(nivel);
                EditorSceneManager.MarkSceneDirty(escena);
                EditorSceneManager.SaveScene(escena);
                log.AppendLine("Escena " + escena.name + ": mapa regenerado desde " + nivel.definicion.name);
            }
            catch (Exception e) { log.AppendLine("Escena " + ruta + ": " + e.Message); }
        }
        if (!string.IsNullOrEmpty(original))
        {
            try { EditorSceneManager.OpenScene(original, OpenSceneMode.Single); } catch { }
        }
    }

    static ConstructorBuilds()
    {
        EditorApplication.delayCall += Revisar;
    }

    private static void Revisar()
    {
        if (!File.Exists(Pedido)) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += Revisar;
            return;
        }
        string contenido = "";
        try { contenido = File.ReadAllText(Pedido); File.Delete(Pedido); }
        catch (Exception e) { Debug.LogWarning("[Builds] " + e.Message); return; }
        Construir(!contenido.Contains("solo_apk"), !contenido.Contains("solo_pc"));
    }

    [MenuItem("REPARALOFRANZ/Construir PC y APK")]
    public static void ConstruirAmbos() { Construir(true, true); }

    [MenuItem("REPARALOFRANZ/Construir solo PC")]
    public static void ConstruirPc() { Construir(true, false); }

    [MenuItem("REPARALOFRANZ/Construir solo APK")]
    public static void ConstruirApk() { Construir(false, true); }

    /// <summary>Versión, icono de la aplicación y logo de la pantalla de inicio (en vez del de Unity).</summary>
    private static void AplicarIdentidad(StringBuilder log)
    {
        try
        {
            PlayerSettings.bundleVersion = Version;
            PlayerSettings.Android.bundleVersionCode = Mathf.Max(PlayerSettings.Android.bundleVersionCode, CodigoVersion);
            // Rendimiento en Android sin tocar la imagen:
            //  - Pre-transformación de Vulkan: el juego dibuja ya girado para la pantalla apaisada (sin un giro extra por cuadro).
            //  - Ritmo de cuadros optimizado (Swappy): cada cuadro sale a tiempo, sin tirones aunque el promedio sea 60.
            //  - Estadísticas de tiempo de cuadro: el contador de FPS muestra cuánto tarda la CPU y la GPU.
            PlayerSettings.vulkanEnablePreTransform = true;
            PlayerSettings.Android.optimizedFramePacing = true;
            PlayerSettings.enableFrameTimingStats = true;
            Texture2D icono = AssetDatabase.LoadAssetAtPath<Texture2D>(RutaIcono);
            if (icono != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icono }, IconKind.Any);
            Sprite logo = AssetDatabase.LoadAssetAtPath<Sprite>(RutaLogo);
            if (logo != null)
            {
                PlayerSettings.SplashScreen.show = true;
                PlayerSettings.SplashScreen.showUnityLogo = false;
                PlayerSettings.SplashScreen.logos = new[] { PlayerSettings.SplashScreenLogo.Create(2.5f, logo) };
                PlayerSettings.SplashScreen.backgroundColor = new Color(0.04f, 0.05f, 0.11f);
                PlayerSettings.SplashScreen.drawMode = PlayerSettings.SplashScreen.DrawMode.AllSequential;
                PlayerSettings.SplashScreen.animationMode = PlayerSettings.SplashScreen.AnimationMode.Dolly;
            }
            AssetDatabase.SaveAssets();
            log.AppendLine("Versión " + Version + (icono != null ? ", icono propio" : ", SIN icono") + (logo != null ? ", logo de inicio" : ", SIN logo"));
        }
        catch (Exception e) { log.AppendLine("Identidad: " + e.Message); }
    }

    private static void Escribir(StringBuilder s)
    {
        try
        {
            Directory.CreateDirectory(Carpeta);
            File.WriteAllText(Informe, s.ToString());
        }
        catch { }
    }

    public static void Construir(bool pc, bool apk)
    {
        StringBuilder log = new StringBuilder();
        log.AppendLine("Build " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"));
        string[] escenas = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        log.AppendLine("Escenas: " + escenas.Length);
        ReconstruirPisos(log);
        ConstructorSupervivencia.Asegurar(log);
        ConstructorTutorial.Asegurar(log);
        ConstructorAtlas.Asegurar(log);
        AplicarIdentidad(log);
        BuildTarget original = EditorUserBuildSettings.activeBuildTarget;
        BuildTargetGroup grupoOriginal = BuildPipeline.GetBuildTargetGroup(original);

        if (pc)
        {
            log.AppendLine("PC: construyendo...");
            Escribir(log);
            // Construcción limpia: los archivos viejos de la carpeta (por ejemplo los punteros de Git LFS que venían en el
            // repositorio) Unity los da por "al día" y no los reemplaza, y el juego no arranca.
            string carpetaPc = Path.GetDirectoryName(RutaPc);
            try { if (Directory.Exists(carpetaPc)) Directory.Delete(carpetaPc, true); }
            catch (Exception e) { log.AppendLine("PC: no se pudo limpiar la carpeta: " + e.Message); }
            Directory.CreateDirectory(carpetaPc);
            BuildPlayerOptions op = new BuildPlayerOptions
            {
                scenes = escenas,
                locationPathName = RutaPc,
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = BuildOptions.None,
            };
            Resultado("PC", BuildPipeline.BuildPlayer(op), log);
            Escribir(log);
        }

        if (apk)
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Android, BuildTarget.Android))
            {
                log.AppendLine("APK: ERROR - falta el módulo 'Android Build Support' (con OpenJDK y Android SDK & NDK) en Unity Hub.");
            }
            else
            {
                log.AppendLine("APK: construyendo (la primera vez tarda varios minutos)...");
                Escribir(log);
                Directory.CreateDirectory(Path.GetDirectoryName(RutaApk));
                // El identificador por defecto (com.DefaultCompany.2D-URP) no es válido en Android.
                PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, IdAndroid);
                PlayerSettings.Android.forceInternetPermission = true;   // multijugador por Wi-Fi
                EditorUserBuildSettings.buildAppBundle = false;
                BuildPlayerOptions op = new BuildPlayerOptions
                {
                    scenes = escenas,
                    locationPathName = RutaApk,
                    target = BuildTarget.Android,
                    targetGroup = BuildTargetGroup.Android,
                    options = BuildOptions.None,
                };
                Resultado("APK", BuildPipeline.BuildPlayer(op), log);
            }
            Escribir(log);
        }

        if (EditorUserBuildSettings.activeBuildTarget != original)
            EditorUserBuildSettings.SwitchActiveBuildTarget(grupoOriginal, original);
        // Carpetas de depuración de Burst: no se distribuyen.
        foreach (string d in new[] { Carpeta + "/PC/Demoledor Unifranz_BurstDebugInformation_DoNotShip",
                                     Carpeta + "/Android/Demoledor Unifranz_BurstDebugInformation_DoNotShip" })
        {
            try { if (Directory.Exists(d)) Directory.Delete(d, true); } catch { }
        }
        log.AppendLine("FIN");
        Escribir(log);
        Debug.Log("[Builds]\n" + log);
    }

    private static void Resultado(string nombre, BuildReport r, StringBuilder log)
    {
        BuildSummary s = r.summary;
        log.AppendLine(nombre + ": " + s.result + "  (" + (s.totalSize / (1024f * 1024f)).ToString("0.0") + " MB, " +
                       s.totalTime.TotalSeconds.ToString("0") + " s, errores " + s.totalErrors + ")");
        if (s.result != BuildResult.Succeeded)
        {
            foreach (BuildStep paso in r.steps)
                foreach (BuildStepMessage m in paso.messages)
                    if (m.type == LogType.Error || m.type == LogType.Exception) log.AppendLine("  " + m.content);
        }
    }
}
