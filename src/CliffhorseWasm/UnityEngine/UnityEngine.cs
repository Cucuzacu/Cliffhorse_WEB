using System;
using System.Collections.Generic;
using System.Reflection;

namespace UnityEngine
{
    public enum KeyCode
    {
        None = 0,
        A = 97,
        D = 100,
        S = 115,
        W = 119,
    }

    public struct Vector3
    {
        public float x;
        public float y;
        public float z;

        public Vector3(float x, float y, float z)
        {
            this.x = x;
            this.y = y;
            this.z = z;
        }

        public static Vector3 zero => new Vector3(0f, 0f, 0f);
        public static Vector3 one => new Vector3(1f, 1f, 1f);
        public static Vector3 up => new Vector3(0f, 1f, 0f);
        public static Vector3 down => new Vector3(0f, -1f, 0f);
        public static Vector3 forward => new Vector3(0f, 0f, 1f);
        public static Vector3 right => new Vector3(1f, 0f, 0f);

        public float sqrMagnitude => x * x + y * y + z * z;
        public float magnitude => MathF.Sqrt(sqrMagnitude);

        public Vector3 normalized
        {
            get
            {
                float m = magnitude;
                return m > 1e-6f ? this / m : zero;
            }
        }

        public static Vector3 operator +(Vector3 a, Vector3 b) => new Vector3(a.x + b.x, a.y + b.y, a.z + b.z);
        public static Vector3 operator -(Vector3 a, Vector3 b) => new Vector3(a.x - b.x, a.y - b.y, a.z - b.z);
        public static Vector3 operator -(Vector3 a) => new Vector3(-a.x, -a.y, -a.z);
        public static Vector3 operator *(Vector3 a, float d) => new Vector3(a.x * d, a.y * d, a.z * d);
        public static Vector3 operator *(float d, Vector3 a) => new Vector3(a.x * d, a.y * d, a.z * d);
        public static Vector3 operator /(Vector3 a, float d) => new Vector3(a.x / d, a.y / d, a.z / d);

        public static float Dot(Vector3 a, Vector3 b) => a.x * b.x + a.y * b.y + a.z * b.z;

        public static Vector3 Cross(Vector3 lhs, Vector3 rhs) =>
            new Vector3(
                lhs.y * rhs.z - lhs.z * rhs.y,
                lhs.z * rhs.x - lhs.x * rhs.z,
                lhs.x * rhs.y - lhs.y * rhs.x
            );

        public static float Distance(Vector3 a, Vector3 b) => (a - b).magnitude;
    }

    public struct Quaternion
    {
        public float x;
        public float y;
        public float z;
        public float w;

        public Quaternion(float x, float y, float z, float w)
        {
            this.x = x;
            this.y = y;
            this.z = z;
            this.w = w;
        }

        public static Quaternion identity => new Quaternion(0f, 0f, 0f, 1f);

        public static Quaternion operator *(Quaternion a, Quaternion b)
        {
            return new Quaternion(
                a.w * b.x + a.x * b.w + a.y * b.z - a.z * b.y,
                a.w * b.y - a.x * b.z + a.y * b.w + a.z * b.x,
                a.w * b.z + a.x * b.y - a.y * b.x + a.z * b.w,
                a.w * b.w - a.x * b.x - a.y * b.y - a.z * b.z
            );
        }

        public static Vector3 operator *(Quaternion rotation, Vector3 point)
        {
            float num = rotation.x * 2f;
            float num2 = rotation.y * 2f;
            float num3 = rotation.z * 2f;
            float num4 = rotation.x * num;
            float num5 = rotation.y * num2;
            float num6 = rotation.z * num3;
            float num7 = rotation.x * num2;
            float num8 = rotation.x * num3;
            float num9 = rotation.y * num3;
            float num10 = rotation.w * num;
            float num11 = rotation.w * num2;
            float num12 = rotation.w * num3;
            Vector3 result;
            result.x = (1f - (num5 + num6)) * point.x + (num7 - num12) * point.y + (num8 + num11) * point.z;
            result.y = (num7 + num12) * point.x + (1f - (num4 + num6)) * point.y + (num9 - num10) * point.z;
            result.z = (num8 - num11) * point.x + (num9 + num10) * point.y + (1f - (num4 + num5)) * point.z;
            return result;
        }

        public static Quaternion Inverse(Quaternion q)
        {
            float norm = q.x * q.x + q.y * q.y + q.z * q.z + q.w * q.w;
            if (norm < 1e-8f) return identity;
            float inv = 1f / norm;
            return new Quaternion(-q.x * inv, -q.y * inv, -q.z * inv, q.w * inv);
        }

        public static Quaternion AngleAxis(float angleDeg, Vector3 axis)
        {
            axis = axis.normalized;
            float half = angleDeg * Mathf.Deg2Rad * 0.5f;
            float s = MathF.Sin(half);
            return new Quaternion(axis.x * s, axis.y * s, axis.z * s, MathF.Cos(half));
        }

        public static Quaternion LookRotation(Vector3 forward, Vector3 upwards)
        {
            Vector3 f = forward.normalized;
            if (f.sqrMagnitude < 1e-6f) return identity;
            Vector3 r = Vector3.Cross(upwards, f).normalized;
            if (r.sqrMagnitude < 1e-6f)
            {
                r = Vector3.Cross(Vector3.right, f).normalized;
            }
            Vector3 u = Vector3.Cross(f, r);

            float m00 = r.x, m01 = u.x, m02 = f.x;
            float m10 = r.y, m11 = u.y, m12 = f.y;
            float m20 = r.z, m21 = u.z, m22 = f.z;

            float trace = m00 + m11 + m22;
            Quaternion q;
            if (trace > 0f)
            {
                float s = MathF.Sqrt(trace + 1f) * 2f;
                q.w = 0.25f * s;
                q.x = (m21 - m12) / s;
                q.y = (m02 - m20) / s;
                q.z = (m10 - m01) / s;
            }
            else if (m00 > m11 && m00 > m22)
            {
                float s = MathF.Sqrt(1f + m00 - m11 - m22) * 2f;
                q.w = (m21 - m12) / s;
                q.x = 0.25f * s;
                q.y = (m01 + m10) / s;
                q.z = (m02 + m20) / s;
            }
            else if (m11 > m22)
            {
                float s = MathF.Sqrt(1f + m11 - m00 - m22) * 2f;
                q.w = (m02 - m20) / s;
                q.x = (m01 + m10) / s;
                q.y = 0.25f * s;
                q.z = (m12 + m21) / s;
            }
            else
            {
                float s = MathF.Sqrt(1f + m22 - m00 - m11) * 2f;
                q.w = (m10 - m01) / s;
                q.x = (m02 + m20) / s;
                q.y = (m12 + m21) / s;
                q.z = 0.25f * s;
            }
            return q;
        }
    }

    public static class Mathf
    {
        public const float PI = MathF.PI;
        public const float Deg2Rad = PI / 180f;
        public const float Rad2Deg = 180f / PI;

        public static float Pow(float f, float p) => MathF.Pow(f, p);
        public static float Sin(float f) => MathF.Sin(f);
        public static float Cos(float f) => MathF.Cos(f);
        public static float Sqrt(float f) => MathF.Sqrt(f);
        public static float Clamp(float value, float min, float max) => value < min ? min : (value > max ? max : value);
        public static float Max(float a, float b) => a > b ? a : b;
        public static float Min(float a, float b) => a < b ? a : b;
    }

    public static class Time
    {
        public static float deltaTime { get; internal set; } = 1f / 60f;
    }

    public static class Input
    {
        private static readonly HashSet<int> _pressedKeys = new HashSet<int>();

        internal static void SetKeyMask(int mask)
        {
            _pressedKeys.Clear();
            if ((mask & 1) != 0) _pressedKeys.Add((int)KeyCode.W);
            if ((mask & 2) != 0) _pressedKeys.Add((int)KeyCode.S);
            if ((mask & 4) != 0) _pressedKeys.Add((int)KeyCode.A);
            if ((mask & 8) != 0) _pressedKeys.Add((int)KeyCode.D);
        }

        public static bool GetKey(KeyCode key) => _pressedKeys.Contains((int)key);
    }

    public class Object
    {
        public string name { get; set; } = string.Empty;

        public static bool operator ==(Object a, Object b) => ReferenceEquals(a, b);
        public static bool operator !=(Object a, Object b) => !ReferenceEquals(a, b);
        public override bool Equals(object obj) => ReferenceEquals(this, obj);
        public override int GetHashCode() => base.GetHashCode();
    }

    public class Component : Object
    {
        public GameObject gameObject { get; internal set; }
        public Transform transform => gameObject.transform;
        public Camera camera => gameObject.GetComponent<Camera>();

        public T GetComponent<T>() where T : Component => gameObject.GetComponent<T>();
    }

    public class Behaviour : Component
    {
        public bool enabled { get; set; } = true;
    }

    public class MonoBehaviour : Behaviour
    {
        internal void InvokeLifecycle(string methodName, params object[] args)
        {
            var m = GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
            );
            m?.Invoke(this, args);
        }
    }

    public class GameObject : Object
    {
        private readonly List<Component> _components = new List<Component>();
        internal static readonly List<GameObject> AllGameObjects = new List<GameObject>();

        public Transform transform { get; }

        public GameObject(string name)
        {
            this.name = name;
            transform = new Transform { gameObject = this };
            _components.Add(transform);
            AllGameObjects.Add(this);
        }

        public T AddComponent<T>() where T : Component, new()
        {
            var comp = new T { gameObject = this, name = name };
            _components.Add(comp);
            return comp;
        }

        public T GetComponent<T>() where T : Component
        {
            foreach (var c in _components)
            {
                if (c is T typed) return typed;
            }
            return null;
        }

        internal IEnumerable<MonoBehaviour> GetMonoBehaviours()
        {
            foreach (var c in _components)
            {
                if (c is MonoBehaviour mb) yield return mb;
            }
        }

        public static GameObject Find(string name)
        {
            foreach (var go in AllGameObjects)
            {
                if (go.name == name) return go;
            }
            return null;
        }

        internal static void ResetRegistry() => AllGameObjects.Clear();
    }

    public class Transform : Component
    {
        private Transform _parent;
        private readonly List<Transform> _children = new List<Transform>();

        public Vector3 localPosition { get; set; } = Vector3.zero;
        public Quaternion localRotation { get; set; } = Quaternion.identity;
        public Vector3 localScale { get; set; } = Vector3.one;

        public Transform parent
        {
            get => _parent;
            set
            {
                _parent?._children.Remove(this);
                _parent = value;
                _parent?._children.Add(this);
            }
        }

        public Vector3 position
        {
            get => _parent == null ? localPosition : _parent.TransformPoint(localPosition);
            set => localPosition = _parent == null ? value : _parent.InverseTransformPoint(value);
        }

        public Quaternion rotation
        {
            get => _parent == null ? localRotation : _parent.rotation * localRotation;
            set => localRotation = _parent == null ? value : Quaternion.Inverse(_parent.rotation) * value;
        }

        public Transform FindChild(string name)
        {
            foreach (var child in _children)
            {
                if (child.gameObject.name == name) return child;
            }
            return null;
        }

        public Transform Find(string name) => FindChild(name);

        public Vector3 TransformPoint(Vector3 point)
        {
            Vector3 scaled = new Vector3(point.x * localScale.x, point.y * localScale.y, point.z * localScale.z);
            Vector3 worldLocal = localPosition + localRotation * scaled;
            return _parent == null ? worldLocal : _parent.TransformPoint(worldLocal);
        }

        public Vector3 InverseTransformPoint(Vector3 worldPoint)
        {
            Vector3 p = _parent == null ? worldPoint : _parent.InverseTransformPoint(worldPoint);
            Vector3 unrot = Quaternion.Inverse(localRotation) * (p - localPosition);
            return new Vector3(
                localScale.x != 0f ? unrot.x / localScale.x : 0f,
                localScale.y != 0f ? unrot.y / localScale.y : 0f,
                localScale.z != 0f ? unrot.z / localScale.z : 0f
            );
        }

        public void LookAt(Vector3 worldPosition)
        {
            Vector3 dir = worldPosition - position;
            if (dir.sqrMagnitude > 1e-6f)
            {
                rotation = Quaternion.LookRotation(dir, Vector3.up);
            }
        }
    }

    public class Camera : Behaviour
    {
    }

    public class TerrainData : Object
    {
        internal int GridWidth;
        internal int GridHeight;
        internal float[] Heights;

        public Vector3 size { get; internal set; }

        public float GetInterpolatedHeight(float normX, float normZ)
        {
            float fx = Mathf.Clamp(normX, 0f, 1f) * (GridWidth - 1);
            float fz = Mathf.Clamp(normZ, 0f, 1f) * (GridHeight - 1);
            int x0 = (int)fx;
            int z0 = (int)fz;
            int x1 = x0 + 1 < GridWidth ? x0 + 1 : x0;
            int z1 = z0 + 1 < GridHeight ? z0 + 1 : z0;
            float tx = fx - x0;
            float tz = fz - z0;

            float h00 = Heights[x0 * GridWidth + z0];
            float h10 = Heights[x1 * GridWidth + z0];
            float h01 = Heights[x0 * GridWidth + z1];
            float h11 = Heights[x1 * GridWidth + z1];

            float hx0 = h00 + (h10 - h00) * tx;
            float hx1 = h01 + (h11 - h01) * tx;
            return hx0 + (hx1 - hx0) * tz;
        }

        public Vector3 GetInterpolatedNormal(float normX, float normZ)
        {
            float stepX = 1f / (GridWidth - 1);
            float stepZ = 1f / (GridHeight - 1);
            float hL = GetInterpolatedHeight(normX - stepX, normZ);
            float hR = GetInterpolatedHeight(normX + stepX, normZ);
            float hD = GetInterpolatedHeight(normX, normZ - stepZ);
            float hU = GetInterpolatedHeight(normX, normZ + stepZ);

            float dx = 2f * stepX * size.x;
            float dz = 2f * stepZ * size.z;
            return new Vector3((hL - hR) / dx, 1f, (hD - hU) / dz).normalized;
        }
    }

    public class Terrain : Component
    {
        public TerrainData terrainData { get; internal set; }
    }

    public class Animator : Behaviour
    {
        public string CurrentState { get; private set; } = "Horse_Idle";

        public void Play(string stateName)
        {
            CurrentState = stateName;
        }
    }

    public class Collider : Component
    {
        public Rigidbody attachedRigidbody => gameObject.GetComponent<Rigidbody>();
    }

    public class SphereCollider : Collider
    {
        public float radius { get; set; } = 0.5f;
        public float WorldRadius => radius * MathF.Max(transform.localScale.x, MathF.Max(transform.localScale.y, transform.localScale.z));
    }

    public class Rigidbody : Component
    {
        public bool isKinematic { get; set; }
        public bool useGravity { get; set; } = true;
        public Vector3 velocity { get; set; }
    }

    public class ControllerColliderHit
    {
        public Collider collider { get; internal set; }
        public Vector3 moveDirection { get; internal set; }
    }

    public class CharacterController : Collider
    {
        public float height { get; set; } = 2f;
        public float radius { get; set; } = 1f;
        public Vector3 center { get; set; } = Vector3.zero;

        internal static Terrain ActiveTerrain;
        internal static readonly List<SphereCollider> SphereColliders = new List<SphereCollider>();

        public void Move(Vector3 motion)
        {
            Vector3 pos = transform.position;
            Vector3 horiz = new Vector3(motion.x, 0f, motion.z);
            bool wasGrounded = false;

            if (ActiveTerrain != null && ActiveTerrain.terrainData != null)
            {
                var td = ActiveTerrain.terrainData;
                float curGroundY = td.GetInterpolatedHeight(pos.x / td.size.x, pos.z / td.size.z);
                float curMinY = curGroundY + height * 0.5f - center.y;
                wasGrounded = pos.y <= curMinY + 0.15f;

                if (wasGrounded && horiz.sqrMagnitude > 1e-8f)
                {
                    Vector3 n = td.GetInterpolatedNormal(pos.x / td.size.x, pos.z / td.size.z);
                    float intoSlope = Vector3.Dot(horiz, n);
                    if (intoSlope < 0f)
                    {
                        Vector3 slid = horiz - n * intoSlope;
                        horiz = new Vector3(slid.x, 0f, slid.z);
                    }
                    else if (intoSlope > 0f)
                    {
                        float hLen = horiz.magnitude;
                        horiz += new Vector3(n.x, 0f, n.z) * (hLen * 0.6f);
                    }
                }
            }

            pos += new Vector3(horiz.x, motion.y, horiz.z);
            bool grounded = false;

            if (ActiveTerrain != null && ActiveTerrain.terrainData != null)
            {
                var td = ActiveTerrain.terrainData;
                pos.x = Mathf.Clamp(pos.x, 5f, td.size.x - 5f);
                pos.z = Mathf.Clamp(pos.z, 5f, td.size.z - 5f);

                float groundY = td.GetInterpolatedHeight(pos.x / td.size.x, pos.z / td.size.z);
                float minY = groundY + height * 0.5f - center.y;
                if (pos.y <= minY)
                {
                    pos.y = minY;
                    grounded = true;
                }
            }

            Vector3 effectiveMotion = grounded ? horiz : new Vector3(horiz.x, motion.y, horiz.z);
            Vector3 dir = effectiveMotion.sqrMagnitude > 1e-8f ? effectiveMotion.normalized : Vector3.zero;

            Vector3 worldCenterOffset = transform.rotation * center;
            foreach (var sphere in SphereColliders)
            {
                if (sphere.gameObject == gameObject) continue;
                Vector3 sPos = sphere.transform.position;
                float combinedR = radius + sphere.WorldRadius;
                Vector3 ccCenter = pos + worldCenterOffset;
                Vector3 diff = ccCenter - sPos;
                float dist = diff.magnitude;
                if (dist < combinedR && dist > 1e-5f)
                {
                    Vector3 pushDir = diff / dist;
                    pos = sPos + pushDir * combinedR - worldCenterOffset;

                    if (dir.sqrMagnitude > 1e-6f && Vector3.Dot(dir, -pushDir) > 0f)
                    {
                        var hit = new ControllerColliderHit
                        {
                            collider = sphere,
                            moveDirection = dir
                        };
                        foreach (var mb in gameObject.GetMonoBehaviours())
                        {
                            mb.InvokeLifecycle("OnControllerColliderHit", hit);
                        }
                    }
                }
            }

            transform.position = pos;
        }
    }
}
