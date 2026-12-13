using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using UnityEngine;

[SupportedOSPlatform("browser")]
public static partial class CliffhorseBridge
{
    [ModuleInitializer]
    internal static void OnModuleLoad()
    {
        Console.WriteLine("Cliffhorse wasm loaded. Yay.");
    }
    private static Transform _horseTransform;
    private static CharacterController _horseCc;
    private static Transform _cameraTransform;
    private static Transform _sphereTransform;
    private static Rigidbody _sphereRb;
    private static SphereCollider _sphereCol;
    private static Animator _horseAnimator;
    private static TerrainData _terrainData;
    private static readonly List<MonoBehaviour> _behaviours = new List<MonoBehaviour>();
    private static readonly float[] _state = new float[22];
    private static readonly byte[] _stateBytes = new byte[22 * 4];
    private static Vector3 _sphereStartPos = new Vector3(1149.96f, 120.54993f, 1307.8357f);
    private static Vector3 _prevHorsePos;

    [JSExport]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(HorseMove))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.All, typeof(LookAtHorse))]
    public static void Init(byte[] terrainHeightsBytes, int gridW, int gridH, float sizeX, float sizeY, float sizeZ)
    {
        GameObject.ResetRegistry();
        CharacterController.SphereColliders.Clear();
        _behaviours.Clear();

        float[] heights = new float[gridW * gridH];
        for (int i = 0; i < heights.Length; i++)
        {
            ushort raw = (ushort)(terrainHeightsBytes[i * 2] | (terrainHeightsBytes[i * 2 + 1] << 8));
            heights[i] = (raw / 32767f) * sizeY;
        }

        _terrainData = new TerrainData
        {
            GridWidth = gridW,
            GridHeight = gridH,
            Heights = heights,
            size = new Vector3(sizeX, sizeY, sizeZ)
        };

        var terrainGo = new GameObject("Terrain");
        var terrainComp = terrainGo.AddComponent<Terrain>();
        terrainComp.terrainData = _terrainData;
        CharacterController.ActiveTerrain = terrainComp;

        var horseRoot = new GameObject("Horse");
        horseRoot.transform.position = new Vector3(1149.96f, 118.34f, 1303.1122f);
        _prevHorsePos = horseRoot.transform.position;
        var cc = horseRoot.AddComponent<CharacterController>();
        cc.height = 2f;
        cc.radius = 1f;
        cc.center = new Vector3(0f, 0f, 0.04f);
        _horseCc = cc;
        var horseMove = horseRoot.AddComponent<HorseMove>();
        _behaviours.Add(horseMove);
        _horseTransform = horseRoot.transform;

        var horseVisual = new GameObject("Horse");
        horseVisual.transform.parent = horseRoot.transform;
        horseVisual.transform.localPosition = new Vector3(0f, -0.87000275f, 0f);
        _horseAnimator = horseVisual.AddComponent<Animator>();

        var camHolder = new GameObject("GameObject");
        camHolder.transform.parent = horseRoot.transform;
        camHolder.transform.localPosition = new Vector3(0f, 4.11f, -4.67f);

        var mainCam = new GameObject("Main Camera");
        mainCam.transform.parent = camHolder.transform;
        mainCam.transform.localPosition = Vector3.zero;
        mainCam.AddComponent<Camera>();
        var lookAt = mainCam.AddComponent<LookAtHorse>();
        _behaviours.Add(lookAt);
        _cameraTransform = mainCam.transform;

        var sphere = new GameObject("Sphere");
        sphere.transform.position = _sphereStartPos;
        sphere.transform.localScale = new Vector3(5f, 5f, 5f);
        _sphereCol = sphere.AddComponent<SphereCollider>();
        _sphereCol.radius = 0.5f;
        _sphereRb = sphere.AddComponent<Rigidbody>();
        _sphereRb.useGravity = true;
        _sphereRb.isKinematic = false;
        CharacterController.SphereColliders.Add(_sphereCol);
        _sphereTransform = sphere.transform;

        foreach (var mb in _behaviours)
        {
            mb.InvokeLifecycle("Start");
        }
    }

    [JSExport]
    public static void ResetScene()
    {
        if (_horseTransform == null) return;
        _horseTransform.position = new Vector3(1149.96f, 118.34f, 1303.1122f);
        _prevHorsePos = _horseTransform.position;
        _sphereTransform.position = _sphereStartPos;
        _sphereTransform.rotation = Quaternion.identity;
        _sphereRb.velocity = Vector3.zero;
    }

    [JSExport]
    public static byte[] Tick(float dt, int keyMask)
    {
        if (_horseTransform == null) return _stateBytes;

        dt = Mathf.Clamp(dt, 0.001f, 0.05f);
        Time.deltaTime = dt;
        Input.SetKeyMask(keyMask);

        foreach (var mb in _behaviours)
        {
            mb.InvokeLifecycle("Update");
        }

        Vector3 horseVel = (_horseTransform.position - _prevHorsePos) / dt;
        _prevHorsePos = _horseTransform.position;

        StepSpherePhysics(dt, horseVel);

        Vector3 hp = _horseTransform.position;
        Quaternion hr = _horseTransform.rotation;
        Vector3 cp = _cameraTransform.position;
        Quaternion cr = _cameraTransform.rotation;
        Vector3 sp = _sphereTransform.position;
        Quaternion sr = _sphereTransform.rotation;

        _state[0] = hp.x; _state[1] = hp.y; _state[2] = hp.z;
        _state[3] = hr.x; _state[4] = hr.y; _state[5] = hr.z; _state[6] = hr.w;
        _state[7] = cp.x; _state[8] = cp.y; _state[9] = cp.z;
        _state[10] = cr.x; _state[11] = cr.y; _state[12] = cr.z; _state[13] = cr.w;
        _state[14] = sp.x; _state[15] = sp.y; _state[16] = sp.z;
        _state[17] = sr.x; _state[18] = sr.y; _state[19] = sr.z; _state[20] = sr.w;
        _state[21] = _horseAnimator.CurrentState == "Horse_Run" ? 1f : 0f;

        Buffer.BlockCopy(_state, 0, _stateBytes, 0, _stateBytes.Length);
        return _stateBytes;
    }

    private static void StepSpherePhysics(float dt, Vector3 horseVel)
    {
        if (_sphereRb == null || _sphereRb.isKinematic || _terrainData == null) return;

        Vector3 vel = _sphereRb.velocity;
        if (_sphereRb.useGravity)
        {
            vel.y -= 9.81f * dt;
        }

        Vector3 pos = _sphereTransform.position + vel * dt;
        float r = _sphereCol.WorldRadius;

        pos.x = Mathf.Clamp(pos.x, r, _terrainData.size.x - r);
        pos.z = Mathf.Clamp(pos.z, r, _terrainData.size.z - r);

        if (_horseTransform != null && _horseCc != null)
        {
            Vector3 hCenter = _horseTransform.TransformPoint(_horseCc.center);
            float halfSpan = MathF.Max(0f, _horseCc.height * 0.5f - _horseCc.radius);
            Vector3 segA = hCenter + Vector3.down * halfSpan;
            Vector3 segB = hCenter + Vector3.up * halfSpan;

            Vector3 closest = ClosestPointOnSegment(pos, segA, segB);
            Vector3 delta = pos - closest;
            float dist = delta.magnitude;
            float minDist = _horseCc.radius + r;

            if (dist < minDist)
            {
                Vector3 normal;
                if (dist > 1e-5f)
                {
                    normal = delta / dist;
                }
                else
                {
                    Vector3 horizAway = new Vector3(pos.x - hCenter.x, 0f, pos.z - hCenter.z);
                    normal = horizAway.sqrMagnitude > 1e-6f ? horizAway.normalized : Vector3.up;
                }

                pos = closest + normal * (minDist + 0.001f);

                Vector3 relVel = vel - horseVel;
                float vn = Vector3.Dot(relVel, normal);
                if (vn < 0f)
                {
                    float bounce = 0.65f;
                    relVel -= normal * ((1f + bounce) * vn);
                    vel = relVel + horseVel;
                }
            }
        }

        float nx = pos.x / _terrainData.size.x;
        float nz = pos.z / _terrainData.size.z;
        float groundY = _terrainData.GetInterpolatedHeight(nx, nz);

        if (pos.y - r <= groundY)
        {
            pos.y = groundY + r;
            Vector3 normal = _terrainData.GetInterpolatedNormal(nx, nz);
            float vn = Vector3.Dot(vel, normal);
            if (vn < 0f)
            {
                float restitution = vn < -2f ? 0.35f : 0f;
                vel -= normal * ((1f + restitution) * vn);
            }
            vel *= MathF.Pow(0.65f, dt);
        }

        Vector3 horizVel = new Vector3(vel.x, 0f, vel.z);
        float speed = horizVel.magnitude;
        if (speed > 0.05f)
        {
            Vector3 axis = Vector3.Cross(Vector3.up, horizVel / speed);
            float angleDeg = (speed * dt / r) * Mathf.Rad2Deg;
            _sphereTransform.rotation = Quaternion.AngleAxis(angleDeg, axis) * _sphereTransform.rotation;
        }

        _sphereTransform.position = pos;
        _sphereRb.velocity = vel;
    }

    private static Vector3 ClosestPointOnSegment(Vector3 point, Vector3 a, Vector3 b)
    {
        Vector3 ab = b - a;
        float lenSq = ab.sqrMagnitude;
        if (lenSq < 1e-8f) return a;
        float t = Mathf.Clamp(Vector3.Dot(point - a, ab) / lenSq, 0f, 1f);
        return a + ab * t;
    }
}

public static class Program
{
    public static void Main() { }
}