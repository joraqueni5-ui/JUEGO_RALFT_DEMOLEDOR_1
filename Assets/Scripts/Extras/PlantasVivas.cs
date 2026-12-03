using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Las plantas del piso se mecen suave (como con el aire acondicionado) y, cuando alguien pasa a su lado, se sacuden y
/// vuelven a su lugar. Busca en el mapa los sprites de macetas y plantas. Es solo visual y cada equipo lo arma igual.
/// InstaladorExtras lo agrega a cada piso cenital.
/// </summary>
public class PlantasVivas : MonoBehaviour
{
    private class Planta
    {
        public Transform t;
        public Quaternion baseRot;
        public float fase, sacudida;
    }

    private readonly List<Planta> plantas = new List<Planta>();

    private IEnumerator Start()
    {
        for (int i = 0; i < 5; i++) yield return null;
        PisoCenital piso = PisoCenital.Actual;
        if (piso == null || piso.Mapa == null) yield break;
        foreach (SpriteRenderer sr in piso.Mapa.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (sr == null || sr.sprite == null) continue;
            string n = (sr.sprite.name + " " + sr.name).ToLowerInvariant();
            if (!n.Contains("maceta") && !n.Contains("planta")) continue;
            if (sr.GetComponentInParent<ObjetoReparable>() != null) continue;   // los reparables tienen su propia animación
            plantas.Add(new Planta { t = sr.transform, baseRot = sr.transform.localRotation, fase = Random.Range(0f, 6.3f) });
            if (plantas.Count >= 40) break;
        }
    }

    private void Update()
    {
        if (plantas.Count == 0) return;
        float t = Time.time, dt = Time.deltaTime;
        for (int i = 0; i < plantas.Count; i++)
        {
            Planta p = plantas[i];
            if (p.t == null) continue;
            Vector2 pos = p.t.position;
            // ¿Alguien pasa cerca? (personajes del juego; en el invitado, los que dibuja el espejo no cuentan).
            foreach (JugadorCenital j in JugadorCenital.Todos)
                if (j != null && j.isActiveAndEnabled && ((Vector2)j.transform.position - pos).sqrMagnitude < 0.5f) p.sacudida = 1f;
            foreach (DemoledorCenital d in DemoledorCenital.Todos)
                if (d != null && d.isActiveAndEnabled && ((Vector2)d.transform.position - pos).sqrMagnitude < 1.2f) p.sacudida = 1.4f;
            p.sacudida = Mathf.MoveTowards(p.sacudida, 0f, dt * 1.2f);
            float ang = Mathf.Sin(t * 1.4f + p.fase) * 1.8f + Mathf.Sin(t * 16f + p.fase) * 9f * p.sacudida;
            p.t.localRotation = p.baseRot * Quaternion.Euler(0f, 0f, ang);
        }
    }
}
