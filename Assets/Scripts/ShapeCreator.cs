using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.EventSystems;
using TMPro;

public class ShapeCreator : MonoBehaviour
{
    [Header("Manettes")]
    [SerializeField] Transform leftController;
    [SerializeField] Transform rightController;

    [Header("Actions")]
    [SerializeField] InputAction freezeAction = new InputAction("Figer / Libérer", InputActionType.Button, "<XRController>{RightHand}/{TriggerButton}");
    [SerializeField] InputAction cancelAction = new InputAction("Annuler", InputActionType.Button, "<XRController>{RightHand}/{SecondaryButton}");

    [Header("Affichage des infos")]
    [SerializeField] GameObject sizeLabel;
    [SerializeField] TMP_Text sizeText;

    [Header("Menu main gauche")]
    [SerializeField] GameObject handMenu;
    [SerializeField] GameObject mainPanel;
    [SerializeField] GameObject editPanel;
    [SerializeField] GameObject objectPanel;

    [Header("Panneau d'édition")]
    [SerializeField] Slider redSlider;
    [SerializeField] Slider greenSlider;
    [SerializeField] Slider blueSlider;
    [SerializeField] Slider rotXSlider;
    [SerializeField] Slider rotYSlider;
    [SerializeField] Slider rotZSlider;
    [SerializeField] Slider scaleSlider;
    [SerializeField] TMP_Text scaleValueText;
    [SerializeField] float maxScale = 3f;
    [SerializeField] Vector2 labelPadding = new Vector2(16f, 10f);
    [SerializeField] Button confirmButton;
    [SerializeField] Button cancelButton;

    [Header("Panneau objet sélectionné")]
    [SerializeField] TMP_Text selectedText;
    [SerializeField] Button modifyButton;
    [SerializeField] Button deleteButton;
    [SerializeField] Button closeButton;

    [Header("Sélection à la main gauche")]
    [SerializeField] InputAction editAction = new InputAction("Éditer", InputActionType.Button, "<XRController>{LeftHand}/{PrimaryButton}");
    [SerializeField] float pointDistance = 10f;

    [Header("Paramètres de création")]
    [SerializeField] Material shapeMaterial;
    [SerializeField] float minSize = 0.05f;
    [SerializeField] bool gravity = false;
    [SerializeField] string shapeLayer = "Shapes";

    struct ShapeInfo
    {
        public PrimitiveType type;
        public bool isRectangle;
        public bool isTriangle;
    }

    readonly Dictionary<GameObject, ShapeInfo> shapes = new Dictionary<GameObject, ShapeInfo>();

    GameObject current;
    PrimitiveType currentType;
    bool isRectangle;
    bool isTriangle;
    static Mesh pyramidMesh;
    bool sizeLocked;
    bool editingExisting;

    GameObject selected;
    bool selectPressed;

    Vector3 scaleBase;
    Quaternion baseRotation;
    Vector3 rotationOffset;

    Vector3 backupPos;
    Quaternion backupRot;
    Vector3 backupScale;
    Color backupColor;

    void OnEnable()
    {
        DisableLeftHandUI();
        freezeAction.performed += OnLock;
        cancelAction.performed += OnCancelAction;
        editAction.performed += OnSelectPressed;
        freezeAction.Enable();
        cancelAction.Enable();
        editAction.Enable();

        SetSliderListeners(true);
        SetButtonListener(confirmButton, Confirm, true);
        SetButtonListener(cancelButton, CancelEdit, true);
        SetButtonListener(modifyButton, ModifySelected, true);
        SetButtonListener(deleteButton, DeleteSelected, true);
        SetButtonListener(closeButton, ClearSelection, true);

        if (sizeLabel) sizeLabel.SetActive(false);
        ShowPanel(mainPanel);
    }

    void OnDisable()
    {
        freezeAction.performed -= OnLock;
        cancelAction.performed -= OnCancelAction;
        editAction.performed -= OnSelectPressed;
        freezeAction.Disable();
        cancelAction.Disable();
        editAction.Disable();

        SetSliderListeners(false);
        SetButtonListener(confirmButton, Confirm, false);
        SetButtonListener(cancelButton, CancelEdit, false);
        SetButtonListener(modifyButton, ModifySelected, false);
        SetButtonListener(deleteButton, DeleteSelected, false);
        SetButtonListener(closeButton, ClearSelection, false);
    }

    void SetSliderListeners(bool on)
    {
        foreach (var s in new[] { redSlider, greenSlider, blueSlider })
        {
            if (s == null) continue;
            if (on) s.onValueChanged.AddListener(OnColorChanged);
            else s.onValueChanged.RemoveListener(OnColorChanged);
        }

        foreach (var s in new[] { rotXSlider, rotYSlider, rotZSlider })
        {
            if (s == null) continue;
            if (on) s.onValueChanged.AddListener(OnRotationChanged);
            else s.onValueChanged.RemoveListener(OnRotationChanged);
        }

        if (scaleSlider)
        {
            scaleSlider.minValue = 0.1f;
            scaleSlider.maxValue = maxScale;
            scaleSlider.wholeNumbers = false;
            if (on) scaleSlider.onValueChanged.AddListener(OnScaleChanged);
            else scaleSlider.onValueChanged.RemoveListener(OnScaleChanged);
        }
    }

    void SetButtonListener(Button button, UnityAction action, bool on)
    {
        if (button == null) return;
        if (on) button.onClick.AddListener(action);
        else button.onClick.RemoveListener(action);
    }

    void ShowPanel(GameObject panel)
    {
        if (mainPanel) mainPanel.SetActive(panel == mainPanel);
        if (editPanel) editPanel.SetActive(panel == editPanel);
        if (objectPanel) objectPanel.SetActive(panel == objectPanel);
    }

    public void StartCube() => StartCreation(PrimitiveType.Cube);
    public void StartRectangle() => StartCreation(PrimitiveType.Cube, true);
    public void StartSphere() => StartCreation(PrimitiveType.Sphere);
    public void StartCylinder() => StartCreation(PrimitiveType.Cylinder);

    public void StartTriangle()
    {
        StartCreation(PrimitiveType.Cube);
        isTriangle = true;
        current.name = "Triangle";

        if (pyramidMesh == null)
        {
            float r = 1f / Mathf.Sqrt(3f);
            Vector3 a = new Vector3(0f, 0f, r);
            Vector3 b = new Vector3(-0.5f, 0f, -r * 0.5f);
            Vector3 c = new Vector3(0.5f, 0f, -r * 0.5f);
            Vector3 top = Vector3.up;
            var vertices = new[] { a, b, c, a, top, b, b, top, c, c, top, a };
            var triangles = new int[vertices.Length];
            for (int i = 0; i < triangles.Length; i++) triangles[i] = i;
            pyramidMesh = new Mesh { name = "Triangle", vertices = vertices, triangles = triangles };
            pyramidMesh.RecalculateNormals();
            pyramidMesh.RecalculateBounds();
        }

        current.GetComponent<MeshFilter>().sharedMesh = pyramidMesh;
        DestroyImmediate(current.GetComponent<Collider>());
        var meshCol = current.AddComponent<MeshCollider>();
        meshCol.sharedMesh = pyramidMesh;
        meshCol.convex = true;
        meshCol.enabled = false;
    }

    void StartCreation(PrimitiveType type, bool rectangle = false)
    {
        if (current != null) CancelEdit();
        selected = null;

        current = GameObject.CreatePrimitive(type);
        if (type == PrimitiveType.Cylinder)
        {
            DestroyImmediate(current.GetComponent<Collider>());
            var meshCol = current.AddComponent<MeshCollider>();
            meshCol.sharedMesh = current.GetComponent<MeshFilter>().sharedMesh;
            meshCol.convex = true;
        }
        current.name = rectangle ? "Rectangle" : type.ToString();
        current.GetComponent<Collider>().enabled = false;
        if (shapeMaterial) current.GetComponent<Renderer>().material = new Material(shapeMaterial);

        currentType = type;
        isRectangle = rectangle;
        isTriangle = false;
        sizeLocked = false;
        editingExisting = false;

        BeginEdit(current.GetComponent<Renderer>().material.color);
    }

    void BeginEdit(Color color)
    {
        if (redSlider) redSlider.SetValueWithoutNotify(color.r);
        if (greenSlider) greenSlider.SetValueWithoutNotify(color.g);
        if (blueSlider) blueSlider.SetValueWithoutNotify(color.b);

        baseRotation = current.transform.rotation;
        rotationOffset = Vector3.zero;
        if (rotXSlider) rotXSlider.SetValueWithoutNotify(0f);
        if (rotYSlider) rotYSlider.SetValueWithoutNotify(0f);
        if (rotZSlider) rotZSlider.SetValueWithoutNotify(0f);
        ResetScaleSlider();

        SetShapesGrabbable(false);
        if (handMenu) handMenu.SetActive(true);
        ShowPanel(sizeLocked ? editPanel : null);
        if (sizeLabel) sizeLabel.SetActive(true);
    }

    void EndEdit()
    {
        current = null;
        SetShapesGrabbable(true);
        if (sizeLabel) sizeLabel.SetActive(false);
        ShowPanel(mainPanel);
    }

    void SetShapesGrabbable(bool grabbable)
    {
        foreach (GameObject obj in shapes.Keys)
            if (obj && obj.TryGetComponent(out XRGrabInteractable grab)) grab.enabled = grabbable;
    }

    void OnColorChanged(float _)
    {
        if (current == null) return;
        current.GetComponent<Renderer>().material.color = new Color(
            redSlider ? redSlider.value : 1f,
            greenSlider ? greenSlider.value : 1f,
            blueSlider ? blueSlider.value : 1f,
            1f);
    }

    void OnRotationChanged(float _)
    {
        rotationOffset = new Vector3(
            rotXSlider ? rotXSlider.value : 0f,
            rotYSlider ? rotYSlider.value : 0f,
            rotZSlider ? rotZSlider.value : 0f);
    }

    Vector3 GetDims()
    {
        Vector3 d = current.transform.localScale;
        if (currentType == PrimitiveType.Cylinder) d.y *= 2f;
        return d;
    }

    void SetDims(Vector3 d)
    {
        if (currentType == PrimitiveType.Cylinder) d.y *= 0.5f;
        current.transform.localScale = d;
    }

    void ResetScaleSlider()
    {
        if (current == null) return;
        scaleBase = GetDims();
        if (scaleSlider) scaleSlider.SetValueWithoutNotify(1f);
        ShowScaleValue(1f);
    }

    void ShowScaleValue(float factor)
    {
        if (scaleValueText) scaleValueText.text = $"×{factor:0.0}";
    }

    void OnScaleChanged(float value)
    {
        if (current == null) return;

        sizeLocked = true;

        float factor = Mathf.Max(0.1f, Mathf.Round(value * 10f) / 10f);
        scaleSlider.SetValueWithoutNotify(factor);
        ShowScaleValue(factor);

        Vector3 d = scaleBase * factor;
        float smallest = Mathf.Min(d.x, Mathf.Min(d.y, d.z));
        if (smallest < minSize) d *= minSize / smallest;
        SetDims(d);
    }

    void OnLock(InputAction.CallbackContext _)
    {
        if (current == null) return;
        if (sizeLocked && RightHandOverUI()) return;
        sizeLocked = !sizeLocked;
        ShowPanel(sizeLocked ? editPanel : null);
    }

    void DisableLeftHandUI()
    {
        if (leftController == null) return;
        foreach (var ray in leftController.GetComponentsInChildren<NearFarInteractor>(true)) ray.enableUIInteraction = false;
        foreach (var ray in leftController.GetComponentsInChildren<XRRayInteractor>(true)) ray.enableUIInteraction = false;
        foreach (var poke in leftController.GetComponentsInChildren<XRPokeInteractor>(true)) poke.enableUIInteraction = false;
    }

    bool RightHandOverUI()
    {
        if (rightController == null || !(EventSystem.current?.currentInputModule is UIInputModule module))
            return false;

        foreach (IUIInteractor interactor in rightController.GetComponentsInChildren<IUIInteractor>())
        {
            if (!interactor.TryGetUIModel(out TrackedDeviceModel model)) continue;
            if (model.currentRaycast.isValid || module.IsPointerOverGameObject(model.pointerId)) return true;
        }

        return false;
    }

    void OnCancelAction(InputAction.CallbackContext _) => CancelEdit();

    void Confirm()
    {
        if (current == null) return;

        current.GetComponent<Collider>().enabled = true;

        if (editingExisting)
        {
            current.GetComponent<XRGrabInteractable>().enabled = true;
        }
        else
        {
            var rb = current.AddComponent<Rigidbody>();
            int layer = LayerMask.NameToLayer(shapeLayer);
            if (layer >= 0) current.layer = layer;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            rb.interpolation = RigidbodyInterpolation.Interpolate;

            var grab = current.AddComponent<XRGrabInteractable>();
            grab.movementType = XRBaseInteractable.MovementType.VelocityTracking;
            grab.smoothPosition = false;
            grab.smoothRotation = false;
            GameObject obj = current;
            grab.selectExited.AddListener(args => OnShapeReleased(obj));

            shapes[obj] = new ShapeInfo { type = currentType, isRectangle = isRectangle, isTriangle = isTriangle };
        }

        PushOutOfColliders(current);
        ApplyGravity(current.GetComponent<Rigidbody>());
        EndEdit();
    }

    readonly Collider[] overlapBuffer = new Collider[32];

    void PushOutOfColliders(GameObject obj)
    {
        var col = obj.GetComponent<Collider>();
        if (col == null) return;

        int mask = 0;
        for (int layer = 0; layer < 32; layer++)
            if (!Physics.GetIgnoreLayerCollision(obj.layer, layer)) mask |= 1 << layer;
        Transform player = leftController ? leftController.root : null;

        for (int pass = 0; pass < 4; pass++)
        {
            Physics.SyncTransforms();
            Bounds b = col.bounds;
            int count = Physics.OverlapBoxNonAlloc(b.center, b.extents, overlapBuffer, Quaternion.identity, mask, QueryTriggerInteraction.Ignore);

            bool moved = false;
            for (int i = 0; i < count; i++)
            {
                Collider other = overlapBuffer[i];
                if (other == col || (player && other.transform.IsChildOf(player))) continue;

                if (Physics.ComputePenetration(col, obj.transform.position, obj.transform.rotation,
                                               other, other.transform.position, other.transform.rotation,
                                               out Vector3 direction, out float distance))
                {
                    obj.transform.position += direction * (distance + 0.002f);
                    moved = true;
                }
            }
            if (!moved) break;
        }
    }

    void CancelEdit()
    {
        if (current == null) return;

        if (editingExisting)
        {
            current.transform.SetPositionAndRotation(backupPos, backupRot);
            current.transform.localScale = backupScale;
            current.GetComponent<Renderer>().material.color = backupColor;
            current.GetComponent<Collider>().enabled = true;
            current.GetComponent<XRGrabInteractable>().enabled = true;
            ApplyGravity(current.GetComponent<Rigidbody>());
        }
        else
        {
            Destroy(current);
        }

        EndEdit();
    }

    void OnShapeReleased(GameObject obj)
    {
        ApplyGravity(obj.GetComponent<Rigidbody>());
    }

    void OnSelectPressed(InputAction.CallbackContext _)
    {
        selectPressed = true;
    }

    void UpdateSelection()
    {
        if (!selectPressed) return;
        selectPressed = false;

        GameObject pointed = PointedShape();
        if (pointed != null) Select(pointed);
        else if (selected != null) ClearSelection();
    }

    GameObject PointedShape()
    {
        int mask = LayerMask.GetMask(shapeLayer);
        if (mask == 0 || leftController == null) return null;

        if (!Physics.Raycast(leftController.position, leftController.forward, out RaycastHit hit,
                             pointDistance, mask, QueryTriggerInteraction.Ignore))
            return null;

        GameObject obj = hit.rigidbody ? hit.rigidbody.gameObject : hit.collider.gameObject;
        return shapes.ContainsKey(obj) ? obj : null;
    }

    void Select(GameObject obj)
    {
        selected = obj;
        if (selectedText)
        {
            Vector3 d = obj.transform.localScale;
            if (shapes.TryGetValue(obj, out var info) && info.type == PrimitiveType.Cylinder) d.y *= 2f;
            d *= 100f;
            selectedText.text = $"<b>{obj.name}</b>\n<size=65%><color=#DDDDDD>{d.x:0} × {d.y:0} × {d.z:0} cm</color></size>";
        }
        if (handMenu) handMenu.SetActive(true);
        ShowPanel(objectPanel);
    }

    void ClearSelection()
    {
        selected = null;
        ShowPanel(mainPanel);
    }

    void ModifySelected()
    {
        if (selected == null || !shapes.TryGetValue(selected, out var info)) return;

        current = selected;
        selected = null;
        currentType = info.type;
        isRectangle = info.isRectangle;
        isTriangle = info.isTriangle;
        editingExisting = true;
        sizeLocked = true;

        backupPos = current.transform.position;
        backupRot = current.transform.rotation;
        backupScale = current.transform.localScale;
        backupColor = current.GetComponent<Renderer>().material.color;

        var rb = current.GetComponent<Rigidbody>();
        if (!rb.isKinematic)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        rb.useGravity = false;
        rb.isKinematic = true;
        current.GetComponent<XRGrabInteractable>().enabled = false;
        current.GetComponent<Collider>().enabled = false;

        BeginEdit(backupColor);
    }

    void DeleteSelected()
    {
        if (selected == null) return;
        shapes.Remove(selected);
        Destroy(selected);
        ClearSelection();
    }

    void UpdateLabel()
    {
        if (sizeLabel == null || sizeText == null) return;

        Vector3 cm = GetDims() * 100f;

        string size;
        switch (currentType)
        {
            case PrimitiveType.Cube when isTriangle: size = $"hauteur {cm.y:0} cm, côté de base {cm.x:0} cm"; break;
            case PrimitiveType.Sphere: size = $"diamètre {cm.x:0} cm"; break;
            case PrimitiveType.Cube when !isRectangle: size = $"côté {cm.x:0} cm"; break;
            case PrimitiveType.Cube: size = $"{cm.x:0} × {cm.y:0} × {cm.z:0} cm (l × h × p)"; break;
            default: size = $"hauteur {cm.y:0} cm, base {cm.x:0} × {cm.z:0} cm"; break;
        }

        Vector3 p = current.transform.position;
        Vector3 r = current.transform.eulerAngles;

        sizeText.text =
            $"Position : {p.x:0.00} ; {p.y:0.00} ; {p.z:0.00} m\n" +
            $"Taille : {size}\n" +
            $"Rotation : {Mathf.DeltaAngle(0, r.x):0}° ; {Mathf.DeltaAngle(0, r.y):0}° ; {Mathf.DeltaAngle(0, r.z):0}°";

        sizeText.textWrappingMode = TextWrappingModes.NoWrap;
        if (sizeLabel.TryGetComponent(out RectTransform panel))
            panel.sizeDelta = sizeText.GetPreferredValues(sizeText.text) + labelPadding * 2f;

        Transform cam = Camera.main.transform;
        Bounds b = current.GetComponent<Renderer>().bounds;
        sizeLabel.transform.position = new Vector3(b.center.x, b.max.y + 0.12f, b.center.z);
        sizeLabel.transform.rotation = Quaternion.LookRotation(sizeLabel.transform.position - cam.position);
    }

    void Update()
    {
        if (current == null)
        {
            UpdateSelection();
            return;
        }

        if (!sizeLocked)
        {
            Vector3 topLeft = leftController.position;
            Vector3 bottomRight = rightController.position;

            switch (currentType)
            {
                case PrimitiveType.Cube when isTriangle:
                {
                    Vector3 axis = bottomRight - topLeft;
                    float height = Mathf.Max(axis.magnitude, minSize);
                    Vector3 up = axis.sqrMagnitude > 0.0001f ? axis.normalized : Vector3.up;
                    Vector3 forward = Vector3.ProjectOnPlane(Camera.main.transform.forward, up);
                    if (forward.sqrMagnitude < 0.0001f) forward = Vector3.ProjectOnPlane(Vector3.right, up);
                    float side = height * Mathf.Sqrt(1.5f);
                    current.transform.SetPositionAndRotation(topLeft, Quaternion.LookRotation(forward.normalized, up));
                    current.transform.localScale = new Vector3(side, height, side);
                    break;
                }
                case PrimitiveType.Cube when isRectangle: UpdateRectangle(topLeft, bottomRight); break;
                case PrimitiveType.Cube: UpdateCube(topLeft, bottomRight); break;
                case PrimitiveType.Sphere: UpdateSphere(topLeft, bottomRight); break;
                case PrimitiveType.Cylinder: UpdateCylinder(topLeft, bottomRight); break;
            }

            baseRotation = current.transform.rotation;
            ResetScaleSlider();
        }

        current.transform.rotation = baseRotation * Quaternion.Euler(rotationOffset);

        UpdateLabel();
    }


    Quaternion HeadYaw()
    {
        Vector3 forward = Vector3.ProjectOnPlane(Camera.main.transform.forward, Vector3.up);
        if (forward.sqrMagnitude < 0.0001f) forward = Vector3.forward;
        return Quaternion.LookRotation(forward.normalized, Vector3.up);
    }

    Vector3 BoxSize(Vector3 a, Vector3 b, Quaternion yaw)
    {
        Vector3 local = Quaternion.Inverse(yaw) * (b - a);
        return new Vector3(
            Mathf.Max(Mathf.Abs(local.x), minSize),
            Mathf.Max(Mathf.Abs(local.y), minSize),
            Mathf.Max(Mathf.Abs(local.z), minSize));
    }

    void UpdateRectangle(Vector3 a, Vector3 b)
    {
        Quaternion yaw = HeadYaw();
        current.transform.SetPositionAndRotation((a + b) * 0.5f, yaw);
        current.transform.localScale = BoxSize(a, b, yaw);
    }
    


    void UpdateCube(Vector3 a, Vector3 b)
    {
        Vector3 diag = b - a;
        float side = Mathf.Max(diag.magnitude / Mathf.Sqrt(3f), minSize);

        Quaternion yaw = HeadYaw();
        Quaternion rot = yaw;

        if (diag.sqrMagnitude > 0.0001f)
        {
            Vector3 local = Quaternion.Inverse(yaw) * diag;
            Vector3 corner = new Vector3(Mathf.Sign(local.x), Mathf.Sign(local.y), Mathf.Sign(local.z)).normalized;
            rot = Quaternion.FromToRotation(yaw * corner, diag.normalized) * yaw;
        }

        current.transform.SetPositionAndRotation((a + b) * 0.5f, rot);
        current.transform.localScale = Vector3.one * side;
    }

    void UpdateSphere(Vector3 a, Vector3 b)
    {
        float diameter = Mathf.Max(Vector3.Distance(a, b), minSize);
        current.transform.SetPositionAndRotation((a + b) * 0.5f, HeadYaw());
        current.transform.localScale = Vector3.one * diameter;
    }

    void UpdateCylinder(Vector3 a, Vector3 b)
    {
        Quaternion yaw = HeadYaw();
        Vector3 box = BoxSize(a, b, yaw);
        current.transform.SetPositionAndRotation((a + b) * 0.5f, yaw);
        current.transform.localScale = new Vector3(box.x, box.y * 0.5f, box.z);
    }

    public void SetGravity(bool enabled)
    {
        gravity = enabled;
        foreach (var obj in new List<GameObject>(shapes.Keys))
        {
            if (obj == null) { shapes.Remove(obj); continue; }
            if (obj == current) continue;
            ApplyGravity(obj.GetComponent<Rigidbody>());
        }
    }

    void ApplyGravity(Rigidbody rb)
    {
        if (rb == null) return;

        if (gravity)
        {
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.WakeUp();
        }
        else
        {
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            rb.useGravity = false;
            rb.isKinematic = true;
        }

        var grab = rb.GetComponent<XRGrabInteractable>();
        if (grab) grab.throwOnDetach = gravity;
    }
}