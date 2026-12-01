using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;

/// <summary>
/// Build mode for the Free Farm. The camera leaves the farmer: drag to look around, scroll to
/// zoom, tap the ground to aim. A preview of the chosen item sits on a green (fits) or red
/// (blocked) footprint; Build places it. Tapping something already built selects it for
/// moving, turning or selling.
/// </summary>
public class BuildController : MonoBehaviour
{
    public enum Mode { Off, Browse, Place, Selected, Move }

    public static BuildController Instance { get; private set; }

    public Mode CurrentMode { get; private set; } = Mode.Off;
    public BuildItem PendingItem { get; private set; }
    public PlacedObject Selected { get; private set; }
    public bool PlacementValid { get; private set; }
    public int Rotation { get; private set; }

    public event Action StateChanged;

    private Camera cam;
    private CameraFollow follow;
    private Vector3 camOffset = new Vector3(0f, 16f, -12f);
    private Vector3 focus;
    private float zoom = 1f;

    private Vector2 pointerDownPos;
    private Vector3 lastDragWorld;
    private bool dragging, pointerDown, pointerOnUi;

    private GameObject ghost;
    private GameObject footprint;
    private MeshRenderer footprintRenderer;
    private Vector3 moveOrigin;
    private int moveOriginRot;

    private static readonly Plane Ground = new Plane(Vector3.up, Vector3.zero);
    private const float Snap = 0.5f;

    private void Awake()
    {
        Instance = this;
    }

    // ---------------- mode control (called by the UI) ----------------

    public void Open()
    {
        if (!FreeFarmManager.IsActive || CurrentMode != Mode.Off) return;
        cam = Camera.main;
        if (cam == null) return;
        follow = cam.GetComponent<CameraFollow>();
        if (follow != null)
        {
            camOffset = follow.Offset;
            follow.enabled = false;
            focus = follow.Target != null ? follow.Target.position : cam.transform.position - camOffset;
        }
        else focus = cam.transform.position - camOffset;
        focus.y = 0f;
        zoom = 1f;
        SetPlayerControl(false);
        UiSkin.Play(Skin?.sfxOpen);
        SetMode(Mode.Browse);
    }

    public void Close()
    {
        if (CurrentMode == Mode.Off) return;
        CancelAction();
        DestroyFootprint();
        if (follow != null) follow.enabled = true;
        SetPlayerControl(true);
        UiSkin.Play(Skin?.sfxClose);
        SetMode(Mode.Off);
    }

    public void BeginPlace(BuildItem item)
    {
        if (item == null || CurrentMode == Mode.Off) return;
        CancelAction();
        PendingItem = item;
        Rotation = 0;
        ghost = MakeGhost(item.prefab);
        UiSkin.Play(Skin?.sfxTab);
        EnsureFootprint();
        SetMode(Mode.Place);
        UpdatePreview();
    }

    public void ConfirmPlace()
    {
        if (CurrentMode == Mode.Place && PendingItem != null)
        {
            Vector3 p = SnappedFocus();
            if (!FreeFarmManager.Instance.IsPlacementValid(PendingItem, p, Rotation, null) || FreeFarmManager.Instance.Cash < PendingItem.price)
            {
                ShakeGhost();
                return;
            }
            BuildItem item = PendingItem;
            PlacedObject po = FreeFarmManager.Instance.Build(item, p, Rotation);
            if (po == null) { ShakeGhost(); return; }
            UiSkin.Play(Skin?.sfxPlace);
            // Keep placing the same item (fences, trees...) until the player taps cancel
            // or runs out of money.
            if (FreeFarmManager.Instance.IsAtLimit(item) || FreeFarmManager.Instance.Cash < item.price) CancelAction();
            UpdatePreview();
            StateChanged?.Invoke();
        }
        else if (CurrentMode == Mode.Move && Selected != null)
        {
            Vector3 p = SnappedFocus();
            if (!FreeFarmManager.Instance.IsPlacementValid(Selected.Item, p, Rotation, Selected)) { ShakeGhost(); return; }
            FreeFarmManager.Instance.Move(Selected, p, Rotation);
            UiSkin.Play(Skin?.sfxPlace);
            SetMode(Mode.Selected);
            UpdatePreview();
        }
    }

    public void Rotate()
    {
        Rotation = (Rotation + 1) % 4;
        UiSkin.Play(Skin?.sfxRotate);
        if (CurrentMode == Mode.Selected && Selected != null)
        {
            // Turn in place when it still fits.
            Vector3 p = Selected.transform.position;
            if (FreeFarmManager.Instance.IsPlacementValid(Selected.Item, p, Rotation, Selected))
                FreeFarmManager.Instance.Move(Selected, p, Rotation);
            else Rotation = Selected.Rotation;
        }
        UpdatePreview();
        StateChanged?.Invoke();
    }

    public void BeginMove()
    {
        if (Selected == null) return;
        moveOrigin = Selected.transform.position;
        moveOriginRot = Selected.Rotation;
        Rotation = Selected.Rotation;
        focus = new Vector3(moveOrigin.x, 0f, moveOrigin.z);
        SetMode(Mode.Move);
        UpdatePreview();
    }

    public void SellSelected()
    {
        if (Selected == null) return;
        UiSkin.Play(FreeFarmManager.Instance.SellValue(Selected) > 0 ? Skin?.sfxRemove : Skin?.sfxClose);
        FreeFarmManager.Instance.Sell(Selected);
        Selected = null;
        SetMode(Mode.Browse);
        UpdatePreview();
    }

    /// <summary>Back out of the current action (placing / moving / selection) to browsing.</summary>
    public void CancelAction()
    {
        if (CurrentMode == Mode.Move && Selected != null)
        {
            Selected.transform.SetPositionAndRotation(moveOrigin, Quaternion.Euler(0f, moveOriginRot * 90f, 0f));
            Selected.Rotation = moveOriginRot;
            Selected.RefreshFootprint();
        }
        if (ghost != null) Destroy(ghost);
        ghost = null;
        PendingItem = null;
        Selected = null;
        if (CurrentMode != Mode.Off) SetMode(Mode.Browse);
        UpdatePreview();
    }

    private void SetMode(Mode m)
    {
        CurrentMode = m;
        StateChanged?.Invoke();
    }

    // ---------------- per frame ----------------

    private void LateUpdate()
    {
        if (CurrentMode == Mode.Off) return;
        if (!FreeFarmManager.IsActive || cam == null) { Close(); return; }

        HandlePointer();

        // Keyboard on desktop / itch: R turns, Esc backs out.
        if (Input.GetKeyDown(KeyCode.R) && CurrentMode != Mode.Browse) Rotate();
        if (Input.GetKeyDown(KeyCode.Escape)) { if (CurrentMode == Mode.Browse) Close(); else CancelAction(); }

        float wheel = Input.mouseScrollDelta.y;
        if (Mathf.Abs(wheel) > 0.01f) zoom = Mathf.Clamp(zoom - wheel * 0.1f, 0.6f, 1.7f);

        Rect bounds = FreeFarmManager.Instance.OwnedBounds();
        focus.x = Mathf.Clamp(focus.x, bounds.xMin + 1f, bounds.xMax - 1f);
        focus.z = Mathf.Clamp(focus.z, bounds.yMin + 1f, bounds.yMax - 1f);

        Vector3 target = focus + camOffset * zoom;
        cam.transform.position = Vector3.Lerp(cam.transform.position, target, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));

        UpdatePreview();
    }

    private void HandlePointer()
    {
        bool down = Input.GetMouseButtonDown(0);
        bool held = Input.GetMouseButton(0);
        bool up = Input.GetMouseButtonUp(0);
        Vector2 pos = Input.mousePosition;

        if (down)
        {
            pointerOnUi = IsPointerOverUi();
            pointerDown = !pointerOnUi;
            dragging = false;
            pointerDownPos = pos;
            if (pointerDown) RayToGround(pos, out lastDragWorld);
            return;
        }

        if (!pointerDown) return;

        if (held)
        {
            if (!dragging && (pos - pointerDownPos).sqrMagnitude > 14f * 14f) dragging = true;
            if (dragging && RayToGround(pos, out Vector3 w))
            {
                // Grab-the-map panning: the ground point under the finger stays under it.
                Vector3 delta = lastDragWorld - w;
                focus += new Vector3(delta.x, 0f, delta.z);
                cam.transform.position += new Vector3(delta.x, 0f, delta.z);
                RayToGround(pos, out lastDragWorld);
            }
        }

        if (up)
        {
            pointerDown = false;
            if (!dragging) OnTap(pos);
            dragging = false;
        }
    }

    private void OnTap(Vector2 screen)
    {
        if (!RayToGround(screen, out Vector3 world)) return;

        if (CurrentMode == Mode.Place || CurrentMode == Mode.Move)
        {
            focus = new Vector3(world.x, 0f, world.z);
            return;
        }

        PlacedObject hit = null;
        foreach (PlacedObject po in FreeFarmManager.Instance.PlacedObjects)
        {
            if (po == null) continue;
            Rect f = po.Footprint;
            if (world.x >= f.xMin && world.x <= f.xMax && world.z >= f.yMin && world.z <= f.yMax) { hit = po; break; }
        }

        if (hit != null)
        {
            Selected = hit;
            Rotation = hit.Rotation;
            UiSkin.Play(Skin?.sfxTab);
            SetMode(Mode.Selected);
        }
        else if (CurrentMode == Mode.Selected)
        {
            Selected = null;
            SetMode(Mode.Browse);
        }
        UpdatePreview();
    }

    private Vector3 SnappedFocus()
    {
        return new Vector3(Mathf.Round(focus.x / Snap) * Snap, 0f, Mathf.Round(focus.z / Snap) * Snap);
    }

    private void UpdatePreview()
    {
        if (FreeFarmManager.Instance == null) return;
        BuildItem item = null;
        Vector3 pos = Vector3.zero;
        PlacedObject ignore = null;

        switch (CurrentMode)
        {
            case Mode.Place:
                item = PendingItem;
                pos = SnappedFocus();
                if (ghost != null)
                {
                    ghost.transform.SetPositionAndRotation(pos + Vector3.up * (0.05f + Mathf.Abs(Mathf.Sin(Time.unscaledTime * 4f)) * 0.12f), Quaternion.Euler(0f, Rotation * 90f, 0f));
                }
                break;
            case Mode.Move:
                item = Selected != null ? Selected.Item : null;
                pos = SnappedFocus();
                ignore = Selected;
                if (Selected != null)
                {
                    Selected.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, Rotation * 90f, 0f));
                    Selected.Rotation = Rotation;
                    Selected.RefreshFootprint();
                }
                break;
            case Mode.Selected:
                item = Selected != null ? Selected.Item : null;
                pos = Selected != null ? Selected.transform.position : Vector3.zero;
                ignore = Selected;
                break;
        }

        if (item == null)
        {
            if (footprint != null) footprint.SetActive(false);
            PlacementValid = false;
            return;
        }

        bool valid = FreeFarmManager.Instance.IsPlacementValid(item, pos, CurrentMode == Mode.Selected ? Selected.Rotation : Rotation, ignore);
        if (CurrentMode == Mode.Place && FreeFarmManager.Instance.Cash < item.price) valid = false;
        if (valid != PlacementValid) { PlacementValid = valid; StateChanged?.Invoke(); }

        EnsureFootprint();
        footprint.SetActive(true);
        Rect fp = FreeFarmManager.FootprintAt(item, pos, CurrentMode == Mode.Selected ? Selected.Rotation : Rotation);
        footprint.transform.position = new Vector3(fp.center.x, 0.04f, fp.center.y);
        footprint.transform.localScale = new Vector3(fp.width, fp.height, 1f);
        BuildCatalog cat = FreeFarmManager.Instance.Catalog;
        if (cat != null) footprintRenderer.sharedMaterial = valid || CurrentMode == Mode.Selected ? cat.ghostValidMaterial : cat.ghostInvalidMaterial;
    }

    // ---------------- helpers ----------------

    private static UiSkin Skin => UiSkin.Get();

    private void ShakeGhost()
    {
        UiSkin.Play(Skin?.sfxInvalid);
        if (footprint == null) return;
        DG.Tweening.ShortcutExtensions.DOKill(footprint.transform, true);
        DG.Tweening.TweenSettingsExtensions.SetUpdate(DG.Tweening.ShortcutExtensions.DOShakePosition(footprint.transform, 0.25f, new Vector3(0.3f, 0f, 0.3f), 20), true);
    }

    private void EnsureFootprint()
    {
        if (footprint != null) return;
        footprint = GameObject.CreatePrimitive(PrimitiveType.Quad);
        footprint.name = "BuildFootprint";
        Destroy(footprint.GetComponent<Collider>());
        footprint.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        footprintRenderer = footprint.GetComponent<MeshRenderer>();
        footprintRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        footprintRenderer.receiveShadows = false;
        footprint.SetActive(false);
    }

    private void DestroyFootprint()
    {
        if (footprint != null) Destroy(footprint);
        footprint = null;
    }

    /// <summary>A look-only copy of a prefab: meshes and materials, no scripts, colliders or obstacles.</summary>
    private static GameObject MakeGhost(GameObject prefab)
    {
        var holder = new GameObject("GhostHolder");
        holder.SetActive(false);
        GameObject copy = Instantiate(prefab, holder.transform); // inactive parent: no Awake runs

        foreach (Canvas c in copy.GetComponentsInChildren<Canvas>(true)) if (c != null) DestroyImmediate(c.gameObject);
        for (int pass = 0; pass < 4; pass++)
        {
            bool any = false;
            Component[] comps = copy.GetComponentsInChildren<Component>(true);
            // Last-added first, so components that require others go before what they need.
            for (int i = comps.Length - 1; i >= 0; i--)
            {
                Component c = comps[i];
                if (c == null || c is Transform || c is MeshFilter || c is MeshRenderer) continue;
                any = true;
                DestroyImmediate(c);
            }
            if (!any) break;
        }
        foreach (MeshFilter mf in copy.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh == null && mf.TryGetComponent(out MeshRenderer mr)) mr.enabled = false;
            else if (mf.TryGetComponent(out MeshRenderer r)) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        copy.name = "BuildGhost";
        copy.transform.SetParent(null, false);
        Destroy(holder);
        copy.SetActive(true);
        return copy;
    }

    private bool RayToGround(Vector2 screen, out Vector3 world)
    {
        world = Vector3.zero;
        if (cam == null) return false;
        Ray r = cam.ScreenPointToRay(screen);
        if (!Ground.Raycast(r, out float d)) return false;
        world = r.GetPoint(d);
        return true;
    }

    private static bool IsPointerOverUi()
    {
        EventSystem es = EventSystem.current;
        if (es == null) return false;
        if (Input.touchCount > 0) return es.IsPointerOverGameObject(Input.GetTouch(0).fingerId);
        return es.IsPointerOverGameObject();
    }

    public static void SetPlayerControl(bool enabled)
    {
        Character player = FindObjectOfType<Character>();
        if (player == null) return;
        player.enabled = enabled;
        NavMeshAgent agent = player.GetComponent<NavMeshAgent>();
        if (!enabled && agent != null && agent.isActiveAndEnabled && agent.isOnNavMesh) agent.velocity = Vector3.zero;
        Animator anim = player.GetComponent<Animator>();
        if (!enabled && anim != null) anim.SetBool("IsMoving", false);
    }
}
