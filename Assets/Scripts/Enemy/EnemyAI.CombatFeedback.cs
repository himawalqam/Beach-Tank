using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public partial class EnemyAI
{
    [Header("Combat hit feedback")]
    [SerializeField] private bool hitFlash = true;
    [SerializeField] private bool hitLean = true;
    [SerializeField] private bool allowHitPush = true;
    [SerializeField, Min(0.01f)] private float hitFlashSeconds = 0.08f;
    [SerializeField, Min(0.01f)] private float comboWindow = 0.7f;
    [SerializeField] private Vector3Int comboTiers = new Vector3Int(3, 6, 10);
    [SerializeField, Range(0f, 1f)] private float impactResistance;
    [SerializeField] private Color hitTint = new Color(1f, 0.84f, 0.61f);

    private enum CorpseStyle { ByHabitat, Ground, Flying, Authored }

    [Header("Combat death feedback")]
    [SerializeField] private CorpseStyle deathStyle;
    [SerializeField, Min(0f)] private float deathDistance = 1f;
    [SerializeField, Min(0f)] private float deathLift = 0.38f;
    [SerializeField, Min(0.05f)] private float deathFlight = 0.38f;
    [SerializeField, Min(0f)] private float corpseHold = 1.45f;
    [SerializeField, Min(0.05f)] private float corpseFade = 0.45f;

    private sealed class ImpactSurface
    {
        public Renderer Renderer;
        public int Index;
        public Material Material;
        public int ColorId;
        public MaterialPropertyBlock Original;
        public MaterialPropertyBlock Work;
    }

    private sealed class LeanPivot
    {
        public Transform Transform;
        public Quaternion Before;
        public Vector3 ScaleBefore;
        public bool Applied;
    }

    private static readonly int BaseTintId = Shader.PropertyToID("_BaseColor");
    private static readonly int ColorId = Shader.PropertyToID("_Color");
    private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
    private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
    private static readonly int DissolveId = Shader.PropertyToID("_Dissolve");
    private static readonly int DissolveMapTransformId = Shader.PropertyToID("_BaseMap_ST");
    private static readonly Color CritTint = new Color(1f, 0.7f, 0.2f);
    private static readonly Color ElectricTint = new Color(0.25f, 0.8f, 1f);
    private static readonly Color RicochetTint = new Color(0.28f, 1f, 0.88f);
    private static readonly RaycastHit[] corpseHits = new RaycastHit[20];
    private static Material dissolveMaterial;
    private static int retainedCorpses;
    private static int movingCorpses;

    private BeachHitCombo hitCombo;
    private readonly List<LeanPivot> leanPivots = new List<LeanPivot>();
    private readonly List<ImpactSurface> impactSurfaces = new List<ImpactSurface>();
    private readonly List<Collider> disabledCorpseColliders = new List<Collider>();
    private readonly Dictionary<Renderer, Material[]> corpseMaterials = new Dictionary<Renderer, Material[]>();
    private MaterialPropertyBlock wideBlock;
    private Action<EnemyAI> releaseCorpse;
    private Vector3 leanAxis;
    private Vector3 hitDirection;
    private Vector3 corpseBaseScale;
    private float squash;
    private float leanDegrees;
    private float leanUntil;
    private float flashUntil;
    private float nextPush;
    private float nextAccent;
    private float poseHoldUntil;
    private float nextPoseHold;
    private float animatorSpeedBeforeHold;
    private bool poseHeld;
    private float corpseGroundClearance;
    private bool cachedImpactRig;
    private bool flashing;
    private bool tookCorpseSlot;
    private bool tookMotionSlot;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetCombatFeedback()
    {
        retainedCorpses = movingCorpses = 0;
        if (dissolveMaterial != null) Destroy(dissolveMaterial);
        dissolveMaterial = null;
    }

    internal void SetCorpseRelease(Action<EnemyAI> release) => releaseCorpse = release;

    private bool AnchoredEnemy => IsBossCombat || elite != null || TrainingDummy
        || archetype != null && archetype.Kind == BeachEnemyKind.Shield;

    private void PresentCombatImpact(BeachCombatImpact impact)
    {
        if (!Application.isPlaying) return;
        float now = Time.time;
        bool lethal = health.CurrentHealth <= 0f;
        bool upgrade = hitCombo.Record(impact.Shot, now, comboWindow, comboTiers);
        bool armored = impact.ShieldContact || archetype != null && archetype.BlocksWithShield(transform.position - impact.Direction)
            || bossController != null && bossController.ArmorClosed;
        bool accent = lethal || (upgrade || impact.Critical || impact.Push >= 0.45f || impact.Ricochet) && now >= nextAccent;
        if (accent) nextAccent = now + 0.12f;
        Color tint = impact.Critical ? CritTint : impact.Kind == BeachImpactKind.Electric ? ElectricTint
            : impact.Kind == BeachImpactKind.Blast || impact.Kind == BeachImpactKind.Fire ? new Color(1f, 0.49f, 0.24f)
            : impact.Kind == BeachImpactKind.Pollution ? new Color(0.45f, 1f, 0.22f)
            : armored ? new Color(0.65f, 0.84f, 1f) : impact.Ricochet ? RicochetTint : hitTint;
        float size = impact.SparkScale * (accent ? 1.25f + 0.18f * hitCombo.Level + (lethal ? 0.18f : 0f) : 1f);
        Vector3 normal = impact.Normal.sqrMagnitude > 0.001f ? impact.Normal : -impact.Direction;
        BeachImpactLook look = BeachImpactLook.Body;
        BeachAudioCue sound = BeachAudioCue.Hit;
        if (armored)
        {
            look = BeachImpactLook.Armor;
            sound = BeachAudioCue.ArmorHit;
        }
        if (impact.Kind == BeachImpactKind.Electric) look = BeachImpactLook.Electric;
        if (accent)
        {
            look = BeachImpactLook.Pressure;
            sound = BeachAudioCue.HeavyHit;
        }
        if (impact.Critical)
        {
            if (accent) look = BeachImpactLook.Critical;
            sound = lethal ? BeachAudioCue.CriticalKill : BeachAudioCue.CriticalHit;
        }
        else if (lethal)
        {
            look = BeachImpactLook.Elimination;
            sound = BeachAudioCue.KillHit;
        }
        else if (impact.ShieldContact)
        {
            look = BeachImpactLook.Armor;
            sound = BeachAudioCue.ArmorHit;
        }
        Color burstTint = tint;
        if (look == BeachImpactLook.Elimination && impact.Kind == BeachImpactKind.Bullet)
            burstTint = Color.Lerp(tint, new Color(1f, 0.41f, 0.14f), 0.72f);
        else if (look == BeachImpactLook.Pressure && impact.Kind == BeachImpactKind.Bullet && !impact.Ricochet)
            burstTint = Color.Lerp(tint, new Color(0.39f, 0.89f, 1f), 0.66f);
        BeachVfx.PlayCombat(accent ? BeachVfx.Cue.CombatShock : BeachVfx.Cue.CombatHit, impact.Point, normal, size, burstTint, look);
        soundscape?.Play(sound, impact.Point);

        if (hitFlash || hitLean) CacheImpactRig();
        if (hitFlash && !flashing)
        {
            SetImpactFlash(tint, impact.Critical);
            flashUntil = now + hitFlashSeconds;
        }
        Vector3 direction = impact.HorizontalDirection(-normal);
        if (!lethal && hitLean && (direction.sqrMagnitude > 0.001f || impact.Direction.sqrMagnitude > 0.001f))
        {
            leanAxis = Vector3.Cross(Vector3.up, direction);
            hitDirection = impact.Direction.sqrMagnitude > 0.001f ? impact.Direction.normalized : direction;
            leanDegrees = (3f + hitCombo.Level * 1.4f + impact.Push * 8f + (impact.Ricochet ? 3f : 0f)) * (AnchoredEnemy ? 0.4f : 1f);
            squash = impact.ShieldContact ? 0.015f : accent ? 0.065f : 0.025f;
            if (AnchoredEnemy) squash *= 0.4f;
            leanUntil = now + 0.15f;
        }
        if (!lethal && accent && !impact.ShieldContact && !AnchoredEnemy && animator != null && animator.enabled
            && animator.speed > 0f && now >= nextPoseHold
            && (impact.Critical || impact.Ricochet || impact.Kind == BeachImpactKind.Heavy || impact.Kind == BeachImpactKind.Blast))
        {
            nextPoseHold = now + 0.22f;
            poseHoldUntil = now + (impact.Ricochet ? 0.035f : 0.045f);
            animatorSpeedBeforeHold = animator.speed;
            animator.speed = 0f;
            poseHeld = true;
        }
        if (lethal || !allowHitPush || AnchoredEnemy || !CanNavigate || CrowdMovementLocked || now < nextPush) return;
        float push = impact.Push * (1f - impactResistance);
        if (push < 0.2f || direction.sqrMagnitude < 0.001f) return;
        nextPush = now + 0.3f;
        Vector3 start = transform.position;
        Vector3 end = BoundedDeathEnd(start, direction, Mathf.Min(1.25f, push), true);
        agent.Move(end - start);
    }

    private void CacheImpactRig()
    {
        if (cachedImpactRig) return;
        cachedImpactRig = true;
        wideBlock = new MaterialPropertyBlock();
        foreach (var renderer in GetComponentsInChildren<Renderer>(true))
        {
            if (!(renderer is SkinnedMeshRenderer) && !(renderer is MeshRenderer)) continue;
            if (renderer.name == "ImpactFlash" || renderer.name == "MuzzleFlash") continue;
            var materials = renderer.sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
            {
                var mat = materials[i];
                if (mat == null) continue;
                int id = mat.HasProperty(BaseTintId) ? BaseTintId : mat.HasProperty(ColorId) ? ColorId : 0;
                if (id == 0) continue;
                impactSurfaces.Add(new ImpactSurface { Renderer = renderer, Index = i, Material = mat, ColorId = id,
                    Original = new MaterialPropertyBlock(), Work = new MaterialPropertyBlock() });
            }
            Transform candidate = renderer is SkinnedMeshRenderer skin && skin.rootBone != null ? skin.rootBone : renderer.transform;
            if (animatedRig != null && animatedRig.transform != transform) candidate = animatedRig.transform;
            if (!candidate.IsChildOf(transform) || candidate == transform) continue;
            while (candidate.parent != transform) candidate = candidate.parent;
            if (candidate.GetComponentInChildren<Collider>(true) != null) continue;
            if (!leanPivots.Exists(item => item.Transform == candidate)) leanPivots.Add(new LeanPivot { Transform = candidate });
        }
    }

    private void SetImpactFlash(Color tint, bool critical)
    {
        flashing = true;
        foreach (var surface in impactSurfaces)
        {
            if (surface.Renderer == null) continue;
            surface.Renderer.GetPropertyBlock(surface.Original, surface.Index);
            surface.Renderer.GetPropertyBlock(surface.Work, surface.Index);
            if (surface.Work.isEmpty) surface.Renderer.GetPropertyBlock(surface.Work);
            Color from = surface.Work.HasColor(surface.ColorId) ? surface.Work.GetColor(surface.ColorId) : surface.Material.GetColor(surface.ColorId);
            Color flash = Color.Lerp(Color.white, tint, critical ? 0.38f : 0.16f) * (critical ? 2.1f : 1.7f);
            flash.a = from.a;
            surface.Work.SetColor(surface.ColorId, flash);
            surface.Renderer.SetPropertyBlock(surface.Work, surface.Index);
        }
    }

    private void RestoreImpactFlash()
    {
        if (!flashing) return;
        flashing = false;
        foreach (var surface in impactSurfaces)
            if (surface.Renderer != null) surface.Renderer.SetPropertyBlock(surface.Original.isEmpty ? null : surface.Original, surface.Index);
    }

    private void LateUpdate()
    {
        float now = Time.time;
        hitCombo.Expire(now, comboWindow);
        if (flashing && now >= flashUntil) RestoreImpactFlash();
        if (currentState == AIState.Dead || now >= leanUntil) return;
        float ease = Mathf.SmoothStep(0f, 1f, (leanUntil - now) / 0.15f);
        float squashEase = Mathf.Clamp01((leanUntil - now - 0.075f) / 0.075f);
        foreach (var pivot in leanPivots)
        {
            if (pivot.Transform == null) continue;
            pivot.Before = pivot.Transform.localRotation;
            pivot.ScaleBefore = pivot.Transform.localScale;
            pivot.Applied = true;
            Vector3 localAxis = pivot.Transform.parent.InverseTransformDirection(leanAxis);
            if (localAxis.sqrMagnitude > 0.001f)
                pivot.Transform.localRotation = Quaternion.AngleAxis(leanDegrees * ease, localAxis) * pivot.Before;
            Vector3 localDirection = pivot.Transform.InverseTransformDirection(hitDirection);
            float depth = squash * squashEase;
            Vector3 scale = Vector3.one * (1f + depth * 0.25f) - new Vector3(localDirection.x * localDirection.x,
                localDirection.y * localDirection.y, localDirection.z * localDirection.z) * (depth * 1.25f);
            pivot.Transform.localScale = Vector3.Scale(pivot.ScaleBefore, scale);
        }
    }

    private void ClearHitLean()
    {
        foreach (var pivot in leanPivots)
        {
            if (pivot.Applied && pivot.Transform != null)
            {
                pivot.Transform.localRotation = pivot.Before;
                pivot.Transform.localScale = pivot.ScaleBefore;
            }
            pivot.Applied = false;
        }
    }

    private void ReleaseImpactPose()
    {
        if (!poseHeld) return;
        poseHeld = false;
        if (animator != null && animator.speed == 0f) animator.speed = animatorSpeedBeforeHold;
    }

    private void DisableCorpseColliders()
    {
        foreach (var collider in GetComponentsInChildren<Collider>(true))
        {
            if (!collider.enabled) continue;
            collider.enabled = false;
            disabledCorpseColliders.Add(collider);
        }
    }

    private void ResetReusedBody()
    {
        if (!health.IsDead) return;
        health.ResetHealth();
        foreach (var collider in disabledCorpseColliders)
            if (collider != null) collider.enabled = true;
        disabledCorpseColliders.Clear();
        agent.enabled = true;
        if (CanNavigate) agent.isStopped = false;
    }

    private void BeginCorpseMotion(BeachCombatImpact impact)
    {
        int budget = BeachVfx.CorpseBudget;
        corpseBaseScale = transform.localScale;
        // Always finish OnDeath listeners before a pooled object can be disabled.
        if (movingCorpses + retainedCorpses >= budget + 6)
        {
            StartCoroutine(ReleaseNextFrame());
            return;
        }
        bool keep = movingCorpses + retainedCorpses < budget;
        movingCorpses++;
        tookMotionSlot = true;
        if (deathStyle == CorpseStyle.Authored) StartCoroutine(AuthoredCorpse(keep));
        else StartCoroutine(TravelCorpse(impact, keep));
    }

    private IEnumerator AuthoredCorpse(bool keep)
    {
        yield return FallToGroundRoutine();
        if (keep) yield return new WaitForSeconds(1f);
        ReleaseCorpse();
    }

    private IEnumerator ReleaseNextFrame()
    {
        yield return null;
        ReleaseCorpse();
    }

    private IEnumerator TravelCorpse(BeachCombatImpact impact, bool keep)
    {
        bool flying = deathStyle == CorpseStyle.Flying || deathStyle == CorpseStyle.ByHabitat
            && habitat != null && !habitat.GroundedMovement;
        Vector3 start = transform.position;
        Vector3 direction = impact.HorizontalDirection(-transform.forward);
        float power = impact.Kind == BeachImpactKind.Blast ? 1f + 0.65f * Mathf.Clamp01(impact.Push)
            : impact.Kind == BeachImpactKind.Heavy ? 1.1f + 0.45f * Mathf.Clamp01(impact.Push) : 1f;
        float range = deathDistance * power * (flying ? 0.55f : 1f);
        if (!keep) range *= 0.75f;
        Vector3 end = BoundedDeathEnd(start, direction, range, !flying);
        if (!TryCorpseGround(end, out Vector3 ground))
        {
            end = start;
            if (!TryCorpseGround(end, out ground)) ground = start - Vector3.up * (flying ? personalHeight : 0f);
        }
        Vector3 axis = Vector3.Cross(Vector3.up, direction);
        Quaternion from = transform.rotation;
        float tumble = flying ? 145f : impact.Kind == BeachImpactKind.Blast ? 105f : 76f;
        Quaternion to = Quaternion.AngleAxis(tumble, axis) * from;
        float duration = flying ? Mathf.Clamp(Mathf.Sqrt(Mathf.Max(0f, start.y - ground.y) * 0.15f), 0.28f, 0.85f)
            : Mathf.Max(0.05f, deathFlight);
        if (!keep) duration *= 0.82f;
        Vector3 landing = new Vector3(end.x, ground.y + corpseGroundClearance, end.z);
        for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
        {
            float progress = Mathf.SmoothStep(0f, 1f, t);
            Vector3 pos = Vector3.Lerp(start, landing, progress);
            pos.y = flying ? Mathf.Lerp(start.y, landing.y, t * t) : pos.y + 4f * t * (1f - t) * deathLift * power;
            if (TryCorpseGround(pos, out Vector3 floor)) pos.y = Mathf.Max(pos.y, floor.y + corpseGroundClearance);
            transform.SetPositionAndRotation(pos, Quaternion.Slerp(from, to, progress));
            yield return null;
        }
        transform.SetPositionAndRotation(landing, to);
        SettleCorpseAboveGround(ground.y);
        BeachVfx.PlayCombat(BeachVfx.Cue.CorpseLanding, ground, Vector3.up, flying ? 0.8f : 1f,
            flying ? new Color(0.5f, 0.8f, 0.25f) : new Color(0.76f, 0.58f, 0.36f), BeachImpactLook.Landing);
        soundscape?.Play(BeachAudioCue.SandLanding, ground);
        if (keep)
        {
            tookMotionSlot = false;
            movingCorpses--;
            tookCorpseSlot = true;
            retainedCorpses++;
            yield return new WaitForSeconds(corpseHold * (0.62f + BeachVfx.CombatQuality * 0.19f));
        }
        RestoreImpactFlash();
        BeginDissolve();
        float fade = Mathf.Max(0.05f, keep ? corpseFade : corpseFade * 0.45f);
        for (float t = 0f; t < 1f; t += Time.deltaTime / fade)
        {
            SetDissolve(t);
            yield return null;
        }
        ReleaseCorpse();
    }

    private Vector3 BoundedDeathEnd(Vector3 start, Vector3 direction, float distance, bool checkNav)
    {
        if (distance <= 0f || direction.sqrMagnitude < 0.001f) return start;
        Vector3 end = start + direction * distance;
        if (checkNav && NavMesh.SamplePosition(start, out NavMeshHit nav, 1f, NavigationFilter)
            && NavMesh.Raycast(nav.position, nav.position + direction * distance, out NavMeshHit edge, NavigationFilter))
        {
            end = start + direction * Mathf.Max(0f, Vector3.Dot(edge.position - nav.position, direction) - 0.16f);
        }
        float allowed = (end - start).magnitude;
        int count = Physics.SphereCastNonAlloc(start + Vector3.up * 0.44f, 0.22f, direction, corpseHits, allowed,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        if (count == corpseHits.Length) return start;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = corpseHits[i];
            if (hit.collider == null || hit.collider.GetComponentInParent<EnemyAI>() != null || hit.collider.GetComponentInParent<PlayerController>() != null) continue;
            allowed = Mathf.Min(allowed, Mathf.Max(0f, hit.distance - 0.12f));
        }
        return start + direction * allowed;
    }

    private void SettleCorpseAboveGround(float floor)
    {
        CacheImpactRig();
        float bottom = float.PositiveInfinity;
        foreach (var surface in impactSurfaces)
        {
            if (surface.Renderer == null || !surface.Renderer.enabled || !surface.Renderer.gameObject.activeInHierarchy) continue;
            bottom = Mathf.Min(bottom, surface.Renderer.bounds.min.y);
        }
        if (bottom < floor) transform.position += Vector3.up * Mathf.Min(0.65f, floor - bottom);
    }

    private static bool TryCorpseGround(Vector3 point, out Vector3 floor)
    {
        int count = Physics.RaycastNonAlloc(point + Vector3.up * 0.65f, Vector3.down, corpseHits, 50f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float nearest = float.PositiveInfinity;
        floor = point;
        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = corpseHits[i];
            if (hit.distance >= nearest || hit.normal.y < 0.45f || hit.collider == null
                || hit.collider.GetComponentInParent<EnemyAI>() != null || hit.collider.GetComponentInParent<PlayerController>() != null) continue;
            nearest = hit.distance;
            floor = hit.point;
        }
        return nearest < float.PositiveInfinity;
    }

    private void BeginDissolve()
    {
        CacheImpactRig();
        if (dissolveMaterial == null)
        {
            var shader = Resources.Load<Shader>("BeachCombat/CorpseDissolve");
            if (shader == null) return;
            dissolveMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
        }
        foreach (var surface in impactSurfaces)
        {
            var renderer = surface.Renderer;
            if (renderer == null || corpseMaterials.ContainsKey(renderer)) continue;
            var original = renderer.sharedMaterials;
            var replacement = (Material[])original.Clone();
            foreach (var slot in impactSurfaces)
                if (slot.Renderer == renderer && slot.Index < replacement.Length) replacement[slot.Index] = dissolveMaterial;
            corpseMaterials.Add(renderer, original);
            renderer.sharedMaterials = replacement;
        }
        foreach (var surface in impactSurfaces)
        {
            if (surface.Renderer == null) continue;
            surface.Renderer.GetPropertyBlock(surface.Original, surface.Index);
            surface.Work.Clear();
            var material = surface.Material;
            int map = material.HasProperty(BaseMapId) ? BaseMapId : MainTexId;
            if (material.HasProperty(map))
            {
                surface.Work.SetTexture(BaseMapId, material.GetTexture(map) ?? Texture2D.whiteTexture);
                Vector2 scale = material.GetTextureScale(map);
                Vector2 offset = material.GetTextureOffset(map);
                surface.Work.SetVector(DissolveMapTransformId, new Vector4(scale.x, scale.y, offset.x, offset.y));
            }
            surface.Renderer.GetPropertyBlock(wideBlock);
            Color color = surface.Original.HasColor(surface.ColorId) ? surface.Original.GetColor(surface.ColorId)
                : wideBlock.HasColor(surface.ColorId) ? wideBlock.GetColor(surface.ColorId) : material.GetColor(surface.ColorId);
            surface.Work.SetColor(BaseTintId, color);
        }
    }

    private void SetDissolve(float amount)
    {
        if (corpseMaterials.Count == 0)
        {
            transform.localScale = corpseBaseScale * Mathf.Lerp(1f, 0.04f, amount);
            return;
        }
        foreach (var surface in impactSurfaces)
        {
            if (surface.Renderer == null) continue;
            surface.Work.SetFloat(DissolveId, amount);
            surface.Renderer.SetPropertyBlock(surface.Work, surface.Index);
        }
    }

    private void ReleaseCorpse()
    {
        if (releaseCorpse != null) releaseCorpse(this);
        else Destroy(gameObject);
    }

    private void ClearCombatPresentation()
    {
        releaseCorpse = null;
        hitCombo.Clear();
        ClearHitLean();
        ReleaseImpactPose();
        RestoreImpactFlash();
        leanUntil = nextPush = nextAccent = nextPoseHold = 0f;
        if (tookCorpseSlot) retainedCorpses = Mathf.Max(0, retainedCorpses - 1);
        if (tookMotionSlot) movingCorpses = Mathf.Max(0, movingCorpses - 1);
        tookCorpseSlot = tookMotionSlot = false;
        foreach (var entry in corpseMaterials)
            if (entry.Key != null) entry.Key.sharedMaterials = entry.Value;
        if (corpseMaterials.Count > 0)
        {
            foreach (var surface in impactSurfaces)
                if (surface.Renderer != null) surface.Renderer.SetPropertyBlock(surface.Original.isEmpty ? null : surface.Original, surface.Index);
            corpseMaterials.Clear();
        }
        if (corpseBaseScale != Vector3.zero) transform.localScale = corpseBaseScale;
        corpseBaseScale = Vector3.zero;
    }
}
