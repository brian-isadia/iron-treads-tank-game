// Minimal Unity 6 API surface stubs used strictly by Tools/UnityCompileCheck
// to verify C# 9.0 syntax, namespaces, and Unity 6 API signatures outside Unity Editor.
using System;

namespace UnityEngine
{
    public class Object
    {
        public string name { get; set; }
        public int GetInstanceID() => 0;
        public static void Destroy(Object obj) { }
        public static void Destroy(Object obj, float t) { }
        public static void DestroyImmediate(Object obj) { }
        public static T Instantiate<T>(T original) where T : Object => original;
        public static T Instantiate<T>(T original, Transform parent) where T : Object => original;
        public static T Instantiate<T>(T original, Vector3 position, Quaternion rotation) where T : Object => original;
        public static T FindFirstObjectByType<T>() where T : Object => default;
        public static T[] FindObjectsByType<T>(FindObjectsSortMode sortMode) where T : Object => Array.Empty<T>();
        public static implicit operator bool(Object exists) => exists != null;
    }

    public enum FindObjectsSortMode { None, InstanceID }
    public enum PrimitiveType { Sphere, Capsule, Cylinder, Cube, Plane, Quad }
    public enum Space { World, Self }
    public enum TextureFormat { RGBA32 }
    public enum LightType { Spot, Directional, Point }
    public enum LightShadows { None, Hard, Soft }
    public enum CameraClearFlags { Skybox, SolidColor }
    public enum TextAnchor { UpperLeft, UpperCenter, UpperRight, MiddleLeft, MiddleCenter, MiddleRight, LowerLeft, LowerCenter, LowerRight }
    public enum FontStyle { Normal, Bold, Italic, BoldAndItalic }
    public enum RuntimeInitializeLoadType { AfterSceneLoad, BeforeSceneLoad }
    public enum ForceMode { Force, Acceleration, Impulse, VelocityChange }
    public enum RigidbodyInterpolation { None, Interpolate, Extrapolate }
    public enum CollisionDetectionMode { Discrete, Continuous, ContinuousDynamic, ContinuousSpeculative }
    [Flags] public enum RigidbodyConstraints { None = 0, FreezePositionX = 2, FreezePositionY = 4, FreezePositionZ = 8, FreezeRotationX = 16, FreezeRotationY = 32, FreezeRotationZ = 64 }
    public enum QueryTriggerInteraction { UseGlobal, Ignore, Collide }
    public enum RenderMode { ScreenSpaceOverlay, ScreenSpaceCamera, WorldSpace }
    public enum ParticleSystemSimulationSpace { Local, World, Custom }
    public enum ParticleSystemShapeType { Sphere, Hemisphere, Cone }
    public enum ParticleSystemStopBehavior { StopEmittingAndClear, StopEmitting }

    public sealed class HeaderAttribute : Attribute { public HeaderAttribute(string header) { } }
    public sealed class RangeAttribute : Attribute { public RangeAttribute(float min, float max) { } }
    public sealed class TextAreaAttribute : Attribute { public TextAreaAttribute(int min, int max) { } }
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = true)]
    public sealed class RequireComponent : Attribute { public RequireComponent(Type t) { } public RequireComponent(Type t1, Type t2) { } }
    public sealed class CreateAssetMenuAttribute : Attribute { public string fileName; public string menuName; }
    public sealed class RuntimeInitializeOnLoadMethodAttribute : Attribute { public RuntimeInitializeOnLoadMethodAttribute(RuntimeInitializeLoadType loadType) { } }

    public struct Vector2
    {
        public float x, y;
        public static readonly Vector2 zero = new Vector2(0, 0);
        public static readonly Vector2 one = new Vector2(1, 1);
        public Vector2(float x, float y) { this.x = x; this.y = y; }
        public float sqrMagnitude => x * x + y * y;
        public float magnitude => (float)Math.Sqrt(sqrMagnitude);
        public Vector2 normalized => magnitude > 1e-5f ? this / magnitude : zero;
        public static float Distance(Vector2 a, Vector2 b) => (a - b).magnitude;
        public static Vector2 ClampMagnitude(Vector2 v, float maxLength) => v.magnitude > maxLength ? v.normalized * maxLength : v;
        public static Vector2 operator +(Vector2 a, Vector2 b) => new Vector2(a.x + b.x, a.y + b.y);
        public static Vector2 operator -(Vector2 a, Vector2 b) => new Vector2(a.x - b.x, a.y - b.y);
        public static Vector2 operator *(Vector2 a, float d) => new Vector2(a.x * d, a.y * d);
        public static Vector2 operator /(Vector2 a, float d) => new Vector2(a.x / d, a.y / d);
    }

    public struct Vector3
    {
        public float x, y, z;
        public static readonly Vector3 zero = new Vector3(0, 0, 0);
        public static readonly Vector3 one = new Vector3(1, 1, 1);
        public static readonly Vector3 up = new Vector3(0, 1, 0);
        public static readonly Vector3 forward = new Vector3(0, 0, 1);
        public static readonly Vector3 right = new Vector3(1, 0, 0);
        public Vector3(float x, float y, float z) { this.x = x; this.y = y; this.z = z; }
        public float sqrMagnitude => x * x + y * y + z * z;
        public float magnitude => (float)Math.Sqrt(sqrMagnitude);
        public Vector3 normalized => magnitude > 1e-5f ? this / magnitude : zero;
        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;
        public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude;
        public static Vector3 Project(Vector3 vector, Vector3 onNormal) => onNormal * Dot(vector, onNormal);
        public static float SignedAngle(Vector3 from, Vector3 to, Vector3 axis) => 0f;
        public static Vector3 SmoothDamp(Vector3 current, Vector3 target, ref Vector3 currentVelocity, float smoothTime) => target;
        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new Vector3(-a.x, -a.y, -a.z);
        public static Vector3 operator *(Vector3 a, float d) => new Vector3(a.x * d, a.y * d, a.z * d);
        public static Vector3 operator *(float d, Vector3 a) => new Vector3(a.x * d, a.y * d, a.z * d);
        public static Vector3 operator /(Vector3 a, float d) => new Vector3(a.x / d, a.y / d, a.z / d);
    }

    public struct Quaternion
    {
        public static readonly Quaternion identity = new Quaternion();
        public static Quaternion Euler(float x, float y, float z) => identity;
        public static Quaternion Euler(Vector3 euler) => identity;
        public static Quaternion LookRotation(Vector3 forward, Vector3 upwards) => identity;
        public static Quaternion RotateTowards(Quaternion from, Quaternion to, float maxDegreesDelta) => to;
        public static Quaternion operator *(Quaternion a, Quaternion b) => identity;
    }

    public struct Color
    {
        public float r, g, b, a;
        public static readonly Color white = new Color(1, 1, 1, 1);
        public Color(float r, float g, float b, float a = 1f) { this.r = r; this.g = g; this.b = b; this.a = a; }
        public static Color Lerp(Color a, Color b, float t) => b;
    }

    public struct LayerMask
    {
        public int value;
        public static implicit operator int(LayerMask mask) => mask.value;
        public static implicit operator LayerMask(int intVal) => new LayerMask { value = intVal };
        public static int NameToLayer(string layerName) => 0;
    }

    public struct Ray { public Vector3 GetPoint(float distance) => Vector3.zero; }
    public struct Plane
    {
        public Plane(Vector3 inNormal, Vector3 inPoint) { }
        public bool Raycast(Ray ray, out float enter) { enter = 0f; return false; }
    }

    public struct RaycastHit
    {
        public Collider collider { get; set; }
        public Vector3 point { get; set; }
        public Vector3 normal { get; set; }
        public float distance { get; set; }
    }

    public static class Mathf
    {
        public const float PI = 3.14159265f;
        public const float Deg2Rad = PI / 180f;
        public static float Abs(float f) => Math.Abs(f);
        public static float Sin(float f) => (float)Math.Sin(f);
        public static float Cos(float f) => (float)Math.Cos(f);
        public static float Exp(float f) => (float)Math.Exp(f);
        public static float Min(float a, float b) => Math.Min(a, b);
        public static float Max(float a, float b) => Math.Max(a, b);
        public static int Max(int a, int b) => Math.Max(a, b);
        public static int Min(int a, int b) => Math.Min(a, b);
        public static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
        public static int Clamp(int v, int min, int max) => v < min ? min : (v > max ? max : v);
        public static float Clamp01(float v) => Clamp(v, 0f, 1f);
        public static float Lerp(float a, float b, float t) => a + (b - a) * Clamp01(t);
        public static float InverseLerp(float a, float b, float v) => 0f;
        public static float MoveTowards(float current, float target, float maxDelta) => target;
        public static int RoundToInt(float f) => (int)Math.Round(f);
        public static int CeilToInt(float f) => (int)Math.Ceiling(f);
        public static float PerlinNoise(float x, float y) => 0.5f;
    }

    public static class Random { public static float Range(float min, float max) => min; }
    public static class Time { public static float deltaTime => 0.016f; public static float unscaledDeltaTime => 0.016f; public static float unscaledTime => 0f; public static float fixedDeltaTime => 0.02f; public static float timeScale { get; set; } = 1f; }
    public static class Debug { public static void Log(object msg) { } public static void LogWarning(object msg) { } public static void LogError(object msg) { } }
    public static class Application { public static string dataPath => ""; public static string persistentDataPath => ""; public static bool isMobilePlatform => false; public static int targetFrameRate { get; set; } }
    public static class QualitySettings { public static int vSyncCount { get; set; } }
    public static class Screen { public static int sleepTimeout { get; set; } }
    public static class SleepTimeout { public const int NeverSleep = -1; }
    public static class JsonUtility { public static string ToJson(object obj, bool prettyPrint) => "{}"; public static T FromJson<T>(string json) => default; }
    public static class Resources { public static T GetBuiltinResource<T>(string path) where T : Object => default; }

    public static class Physics
    {
        public static bool Raycast(Vector3 origin, Vector3 dir, out RaycastHit hitInfo, float maxDist, int layerMask, QueryTriggerInteraction q) { hitInfo = default; return false; }
        public static int RaycastNonAlloc(Vector3 origin, Vector3 dir, RaycastHit[] results, float maxDist, int layerMask, QueryTriggerInteraction q) => 0;
        public static int OverlapSphereNonAlloc(Vector3 pos, float radius, Collider[] results, int layerMask, QueryTriggerInteraction q) => 0;
        public static void IgnoreLayerCollision(int layer1, int layer2, bool ignore) { }
    }

    public class Component : Object
    {
        public GameObject gameObject { get; } = new GameObject();
        public Transform transform { get; } = new Transform();
        public T GetComponent<T>() => default;
        public T GetComponentInChildren<T>() => default;
        public T[] GetComponentsInChildren<T>(bool includeInactive = false) => Array.Empty<T>();
        public T GetComponentInParent<T>() => default;
        public T[] GetComponentsInParent<T>(bool includeInactive = false) => Array.Empty<T>();
    }

    public class Behaviour : Component { public bool enabled { get; set; } = true; }
    public class MonoBehaviour : Behaviour { }
    public class ScriptableObject : Object { public static T CreateInstance<T>() where T : ScriptableObject => default; }

    public class GameObject : Object
    {
        public GameObject() { }
        public GameObject(string name) { this.name = name; }
        public GameObject(string name, params Type[] components) { this.name = name; }
        public Transform transform { get; } = new Transform();
        public string tag { get; set; }
        public int layer { get; set; }
        public void SetActive(bool value) { }
        public T AddComponent<T>() where T : Component => default;
        public T GetComponent<T>() => default;
        public static GameObject CreatePrimitive(PrimitiveType type) => new GameObject();
    }

    public class Transform : Component
    {
        public Vector3 position { get; set; }
        public Vector3 localPosition { get; set; }
        public Quaternion rotation { get; set; }
        public Quaternion localRotation { get; set; }
        public Vector3 localScale { get; set; }
        public Vector3 forward => Vector3.forward;
        public Vector3 right => Vector3.right;
        public Transform root => this;
        public int childCount => 0;
        public Transform GetChild(int index) => this;
        public void SetParent(Transform parent, bool worldPositionStays = true) { }
        public void SetPositionAndRotation(Vector3 pos, Quaternion rot) { }
        public void Rotate(Vector3 axis, float angle, Space relativeTo = Space.Self) { }
    }

    public class RectTransform : Transform
    {
        public Vector2 anchorMin { get; set; }
        public Vector2 anchorMax { get; set; }
        public Vector2 pivot { get; set; }
        public Vector2 anchoredPosition { get; set; }
        public Vector2 sizeDelta { get; set; }
        public Vector2 offsetMin { get; set; }
        public Vector2 offsetMax { get; set; }
    }

    public static class RectTransformUtility
    {
        public static bool ScreenPointToLocalPointInRectangle(RectTransform rect, Vector2 screenPoint, Camera cam, out Vector2 localPoint)
        {
            localPoint = Vector2.zero;
            return true;
        }
    }

    public class Rigidbody : Component
    {
        public float mass { get; set; }
        public bool useGravity { get; set; }
        public bool isKinematic { get; set; }
        public float linearDamping { get; set; }
        public float angularDamping { get; set; }
        public Vector3 linearVelocity { get; set; }
        public Vector3 angularVelocity { get; set; }
        public RigidbodyInterpolation interpolation { get; set; }
        public CollisionDetectionMode collisionDetectionMode { get; set; }
        public RigidbodyConstraints constraints { get; set; }
        public void AddForce(Vector3 force, ForceMode mode = ForceMode.Force) { }
        public void AddTorque(Vector3 torque, ForceMode mode = ForceMode.Force) { }
    }

    public class Collider : Component { public bool enabled { get; set; } = true; public Vector3 ClosestPoint(Vector3 pos) => pos; }
    public class BoxCollider : Collider { public Vector3 size { get; set; } public Vector3 center { get; set; } }

    public class Shader : Object
    {
        public static Shader Find(string name) => new Shader();
        public static int PropertyToID(string name) => 0;
    }

    public class Texture : Object { }
    public class Texture2D : Texture
    {
        public Texture2D(int width, int height, TextureFormat format, bool mipChain) { }
        public void SetPixels(Color[] colors) { }
        public void Apply() { }
        public byte[] EncodeToPNG() => Array.Empty<byte>();
    }

    public class Material : Object
    {
        public Material(Shader shader) { }
        public Shader shader { get; set; }
        public bool enableInstancing { get; set; }
        public int renderQueue { get; set; }
        public bool HasProperty(string name) => true;
        public void SetColor(string name, Color value) { }
        public void SetFloat(string name, float value) { }
        public void SetTexture(string name, Texture value) { }
        public void SetTextureOffset(string name, Vector2 value) { }
        public void SetTextureScale(string name, Vector2 value) { }
        public void SetOverrideTag(string tag, string val) { }
        public void EnableKeyword(string keyword) { }
    }

    public class MaterialPropertyBlock { public void SetColor(int id, Color value) { } }

    public class Renderer : Component
    {
        public bool enabled { get; set; } = true;
        public Material sharedMaterial { get; set; }
        public Rendering.ShadowCastingMode shadowCastingMode { get; set; }
        public void GetPropertyBlock(MaterialPropertyBlock mpb) { }
        public void SetPropertyBlock(MaterialPropertyBlock mpb) { }
    }

    public class MeshRenderer : Renderer { }
    public class Mesh : Object { public Vector3[] vertices { get; set; } public int[] triangles { get; set; } public void MarkDynamic() { } public void RecalculateBounds() { } }
    public class MeshFilter : Component { public Mesh sharedMesh { get; set; } }
    public class TrailRenderer : Renderer { public float time { get; set; } public float startWidth { get; set; } public float endWidth { get; set; } public Color startColor { get; set; } public Color endColor { get; set; } public void Clear() { } }

    public class ParticleSystem : Component
    {
        public MainModule main => default;
        public EmissionModule emission => default;
        public ShapeModule shape => default;
        public void Clear(bool withChildren) { }
        public void Play(bool withChildren) { }
        public void Stop(bool withChildren, ParticleSystemStopBehavior stopBehavior) { }
        public struct MinMaxCurve { public static implicit operator MinMaxCurve(float v) => default; }
        public struct MinMaxGradient { public static implicit operator MinMaxGradient(Color c) => default; }
        public struct Burst { public Burst(float time, short count) { } }
        public struct MainModule { public float duration { get; set; } public bool loop { get; set; } public bool playOnAwake { get; set; } public MinMaxCurve startLifetime { get; set; } public MinMaxCurve startSpeed { get; set; } public MinMaxCurve startSize { get; set; } public MinMaxGradient startColor { get; set; } public int maxParticles { get; set; } public ParticleSystemSimulationSpace simulationSpace { get; set; } }
        public struct EmissionModule { public MinMaxCurve rateOverTime { get; set; } public void SetBursts(Burst[] bursts) { } }
        public struct ShapeModule { public ParticleSystemShapeType shapeType { get; set; } public float radius { get; set; } }
    }

    public class ParticleSystemRenderer : Renderer { }
    public class Light : Behaviour { public LightType type { get; set; } public float intensity { get; set; } public LightShadows shadows { get; set; } public Color color { get; set; } }
    public class Camera : Behaviour
    {
        public static Camera main { get; set; }
        public float fieldOfView { get; set; }
        public CameraClearFlags clearFlags { get; set; }
        public Color backgroundColor { get; set; }
        public Ray ScreenPointToRay(Vector3 pos) => default;
        public Vector3 WorldToScreenPoint(Vector3 pos) => pos;
    }

    public class AudioListener : Behaviour { }
    public class AudioClip : Object { }
    public class AudioSource : Behaviour
    {
        public AudioClip clip { get; set; }
        public bool loop { get; set; }
        public bool playOnAwake { get; set; }
        public float spatialBlend { get; set; }
        public float minDistance { get; set; }
        public float maxDistance { get; set; }
        public float pitch { get; set; }
        public float volume { get; set; }
        public bool isPlaying => false;
        public void Play() { }
        public void Stop() { }
    }
    public class AudioLowPassFilter : Behaviour { public float cutoffFrequency { get; set; } }
    public class Font : Object { }
    public class Canvas : Behaviour { public RenderMode renderMode { get; set; } }
}

namespace UnityEngine.Rendering
{
    public enum ShadowCastingMode { Off, On, TwoSided, ShadowsOnly }
    public enum BlendMode { Zero = 0, One = 1, SrcAlpha = 5, OneMinusSrcAlpha = 10 }
    public enum RenderQueue { Background = 1000, Geometry = 2000, Transparent = 3000 }
    public enum GraphicsDeviceType { OpenGLES3 = 11, Vulkan = 21 }
}

namespace UnityEngine.Pool
{
    public class ObjectPool<T> where T : class
    {
        public ObjectPool(Func<T> createFunc, Action<T> actionOnGet = null, Action<T> actionOnRelease = null, Action<T> actionOnDestroy = null, bool collectionCheck = true, int defaultCapacity = 10, int maxSize = 10000) { }
        public int CountActive => 0;
        public int CountInactive => 0;
        public T Get() => default;
        public void Release(T element) { }
    }
}

namespace UnityEngine.AI
{
    public enum NavMeshObstacleShape { Capsule, Box }
    public class NavMeshObstacle : Behaviour
    {
        public NavMeshObstacleShape shape { get; set; }
        public Vector3 size { get; set; }
        public Vector3 center { get; set; }
        public bool carving { get; set; }
        public bool carveOnlyStationary { get; set; }
    }
    public class NavMeshAgent : Behaviour
    {
        public float radius { get; set; }
        public float height { get; set; }
        public float speed { get; set; }
        public float angularSpeed { get; set; }
        public float acceleration { get; set; }
        public bool updatePosition { get; set; }
        public bool updateRotation { get; set; }
        public bool isOnNavMesh => false;
        public bool hasPath => false;
        public Vector3 nextPosition { get; set; }
        public Vector3 desiredVelocity => Vector3.zero;
        public bool SetDestination(Vector3 target) => true;
        public void ResetPath() { }
    }
}

namespace Unity.AI.Navigation
{
    public enum CollectObjects { All, Volume, Children }
    public class NavMeshSurface : UnityEngine.Behaviour
    {
        public CollectObjects collectObjects { get; set; }
        public void BuildNavMesh() { }
    }
}

namespace UnityEngine.SceneManagement
{
    public struct Scene { public string name => ""; }
    public static class SceneManager
    {
        public static Scene GetActiveScene() => default;
        public static void LoadScene(string sceneName) { }
    }
}

namespace UnityEngine.EventSystems
{
    public class PointerEventData { public Vector2 position; public Camera pressEventCamera; }
    public interface IPointerDownHandler { void OnPointerDown(PointerEventData eventData); }
    public interface IDragHandler { void OnDrag(PointerEventData eventData); }
    public interface IPointerUpHandler { void OnPointerUp(PointerEventData eventData); }
    public interface IPointerExitHandler { void OnPointerExit(PointerEventData eventData); }
    public class EventSystem : Behaviour { }
}

namespace UnityEngine.UI
{
    public class Graphic : MonoBehaviour { public Color color { get; set; } public bool raycastTarget { get; set; } }
    public class MaskableGraphic : Graphic { }
    public class Image : MaskableGraphic
    {
        public enum Type { Simple, Sliced, Tiled, Filled }
        public enum FillMethod { Horizontal, Vertical, Radial90, Radial180, Radial360 }
        public Type type { get; set; }
        public FillMethod fillMethod { get; set; }
        public float fillAmount { get; set; }
    }
    public class Text : MaskableGraphic
    {
        public Font font { get; set; }
        public string text { get; set; }
        public int fontSize { get; set; }
        public FontStyle fontStyle { get; set; }
        public TextAnchor alignment { get; set; }
    }
    public class Outline : Behaviour { public Color effectColor { get; set; } public Vector2 effectDistance { get; set; } }
    public class Selectable : MonoBehaviour { public bool interactable { get; set; } public Graphic targetGraphic { get; set; } }
    public class Button : Selectable
    {
        public ButtonClickedEvent onClick { get; } = new ButtonClickedEvent();
        public class ButtonClickedEvent { public void AddListener(Action call) { } }
    }
    public class CanvasScaler : MonoBehaviour
    {
        public enum ScaleMode { ConstantPixelSize, ScaleWithScreenSize, ConstantPhysicalSize }
        public ScaleMode uiScaleMode { get; set; }
        public Vector2 referenceResolution { get; set; }
        public float matchWidthOrHeight { get; set; }
    }
    public class GraphicRaycaster : MonoBehaviour { }
}

namespace UnityEngine.InputSystem
{
    public class InputAction
    {
        public T ReadValue<T>() where T : struct => default;
        public bool IsPressed() => false;
        public bool WasPressedThisFrame() => false;
    }
    public class InputActionMap { public InputAction FindAction(string name, bool throwIfNotFound = false) => null; }
    public class InputActionAsset : UnityEngine.ScriptableObject
    {
        public void Enable() { }
        public void Disable() { }
        public InputActionMap FindActionMap(string name, bool throwIfNotFound = false) => null;
    }
}

namespace UnityEngine.InputSystem.UI
{
    public class InputSystemUIInputModule : UnityEngine.MonoBehaviour { }
}

namespace UnityEditor
{
    [Flags] public enum StaticEditorFlags { ContributeGI = 1, OccluderStatic = 2, BatchingStatic = 4, OccludeeStatic = 16 }
    public enum ImportAssetOptions { Default = 0, ForceUpdate = 1 }
    public enum UIOrientation { Portrait, LandscapeLeft, LandscapeRight, AutoRotation }
    public enum ScriptingImplementation { Mono2x, IL2CPP }
    [Flags] public enum AndroidArchitecture { None = 0, ARMv7 = 1, ARM64 = 2 }
    public enum ManagedStrippingLevel { Disabled, Low, Medium, High, Minimal }
    public enum AndroidSdkVersions { AndroidApiLevelAuto = 0, AndroidApiLevel26 = 26 }
    public enum BuildTarget { Android = 13 }
    [Flags] public enum BuildOptions { None = 0 }

    public sealed class MenuItem : Attribute { public MenuItem(string itemName, bool isValidateFunction = false, int priority = 1000) { } }

    public sealed class SerializedProperty
    {
        public int arraySize { get; }
        public int intValue { get; set; }
        public string stringValue { get; set; }
        public SerializedProperty GetArrayElementAtIndex(int index) => this;
        public void InsertArrayElementAtIndex(int index) { }
    }

    public sealed class SerializedObject
    {
        public SerializedObject(UnityEngine.Object obj) { }
        public SerializedProperty FindProperty(string path) => null;
        public void ApplyModifiedPropertiesWithoutUndo() { }
    }

    public static class AssetDatabase
    {
        public static T LoadAssetAtPath<T>(string path) where T : UnityEngine.Object => default;
        public static UnityEngine.Object LoadMainAssetAtPath(string path) => null;
        public static void CreateAsset(UnityEngine.Object asset, string path) { }
        public static void ImportAsset(string path, ImportAssetOptions options = ImportAssetOptions.Default) { }
        public static void SaveAssets() { }
        public static void Refresh() { }
    }

    public static class EditorUtility
    {
        public static void SetDirty(UnityEngine.Object target) { }
        public static bool DisplayDialog(string title, string message, string ok) => true;
    }

    public static class PrefabUtility
    {
        public static UnityEngine.GameObject SaveAsPrefabAsset(UnityEngine.GameObject instanceRoot, string assetPath) => instanceRoot;
        public static UnityEngine.Object InstantiatePrefab(UnityEngine.Object assetComponentOrGameObject, UnityEngine.Transform parent = null) => assetComponentOrGameObject;
    }

    public static class GameObjectUtility
    {
        public static void SetStaticEditorFlags(UnityEngine.GameObject go, StaticEditorFlags flags) { }
    }

    public sealed class EditorBuildSettingsScene
    {
        public string path;
        public bool enabled;
        public EditorBuildSettingsScene(string path, bool enabled) { this.path = path; this.enabled = enabled; }
    }

    public static class EditorBuildSettings { public static EditorBuildSettingsScene[] scenes { get; set; } = Array.Empty<EditorBuildSettingsScene>(); }

    public static class PlayerSettings
    {
        public static string companyName { get; set; }
        public static string productName { get; set; }
        public static UIOrientation defaultInterfaceOrientation { get; set; }
        public static bool allowedAutorotateToLandscapeLeft { get; set; }
        public static bool allowedAutorotateToLandscapeRight { get; set; }
        public static bool allowedAutorotateToPortrait { get; set; }
        public static bool allowedAutorotateToPortraitUpsideDown { get; set; }
        public static void SetApplicationIdentifier(Build.NamedBuildTarget target, string id) { }
        public static void SetScriptingBackend(Build.NamedBuildTarget target, ScriptingImplementation backend) { }
        public static void SetManagedStrippingLevel(Build.NamedBuildTarget target, ManagedStrippingLevel level) { }
        public static void SetUseDefaultGraphicsAPIs(BuildTarget target, bool automatic) { }
        public static void SetGraphicsAPIs(BuildTarget target, UnityEngine.Rendering.GraphicsDeviceType[] apis) { }

        public static class Android
        {
            public static AndroidArchitecture targetArchitectures { get; set; }
            public static AndroidSdkVersions minSdkVersion { get; set; }
            public static AndroidSdkVersions targetSdkVersion { get; set; }
        }
    }

    public struct BuildPlayerOptions
    {
        public string[] scenes;
        public string locationPathName;
        public BuildTarget target;
        public BuildOptions options;
    }

    public static class BuildPipeline
    {
        public static Build.Reporting.BuildReport BuildPlayer(BuildPlayerOptions options) => new Build.Reporting.BuildReport();
    }
}

namespace UnityEditor.Build
{
    public readonly struct NamedBuildTarget { public static readonly NamedBuildTarget Android = default; }
}

namespace UnityEditor.Build.Reporting
{
    public enum BuildResult { Unknown, Succeeded, Failed, Cancelled }
    public struct BuildSummary { public BuildResult result; public ulong totalSize; }
    public class BuildReport { public BuildSummary summary; }
}

namespace UnityEditor.SceneManagement
{
    public enum NewSceneSetup { EmptyScene, DefaultGameObjects }
    public enum NewSceneMode { Single, Additive }
    public enum OpenSceneMode { Single, Additive }
    public static class EditorSceneManager
    {
        public static UnityEngine.SceneManagement.Scene NewScene(NewSceneSetup setup, NewSceneMode mode) => default;
        public static bool SaveScene(UnityEngine.SceneManagement.Scene scene, string dstScenePath = "") => true;
        public static UnityEngine.SceneManagement.Scene OpenScene(string scenePath, OpenSceneMode mode = OpenSceneMode.Single) => default;
    }
}
