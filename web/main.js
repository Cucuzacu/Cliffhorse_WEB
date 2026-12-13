import * as THREE from "three";
import { dotnet } from "./wasm/wwwroot/_framework/dotnet.js";

const positionEl = document.getElementById("position");
const resetBtn = document.getElementById("resetBtn");
const mobileToggle = document.getElementById("mobileControlsToggle");
const mobileControlsEl = document.getElementById("mobileControls");

// unity is left handed, three.js is right handed so we use x-axis reflection
// pos(x,y,z) -> (-x, y, z)
// quat(x,y,z,w) -> (x, -y, -z, w)
function uPos(x, y, z) {
  return new THREE.Vector3(-x, y, z);
}
function uQuat(x, y, z, w) {
  return new THREE.Quaternion(x, -y, -z, w);
}

async function main() {
  const { getAssemblyExports, getConfig } = await dotnet
    .withDiagnosticTracing(false)
    .create();

  const config = getConfig();
  const exports = await getAssemblyExports(config.mainAssemblyName);
  const bridge = exports.CliffhorseBridge;

  const [scene, horseData, palmData, heightsBuf, grassBuf] = await Promise.all([
    fetch("./assets/scene.json").then((r) => r.json()),
    fetch("./assets/horse.json").then((r) => r.json()),
    fetch("./assets/palm.json").then((r) => r.json()),
    fetch("./assets/terrain_heights.bin").then((r) => r.arrayBuffer()),
    fetch("./assets/terrain_grass.bin").then((r) => r.arrayBuffer()),
  ]);

  const terrainInfo = scene.terrain;
  const heightsBytes = new Uint8Array(heightsBuf);
  bridge.Init(
    heightsBytes,
    terrainInfo.width,
    terrainInfo.height,
    terrainInfo.worldSize[0],
    terrainInfo.worldSize[1],
    terrainInfo.worldSize[2]
  );

  const renderer = new THREE.WebGLRenderer({ antialias: true });
  renderer.setPixelRatio(Math.min(window.devicePixelRatio, 2));
  renderer.setSize(window.innerWidth, window.innerHeight);
  renderer.outputColorSpace = THREE.SRGBColorSpace;
  renderer.shadowMap.enabled = true;
  renderer.shadowMap.type = THREE.PCFShadowMap;
  document.body.appendChild(renderer.domElement);

  const bg = scene.camera.bgColor;
  const bgColor = new THREE.Color(bg[0], bg[1], bg[2]);
  const threeScene = new THREE.Scene();
  threeScene.background = bgColor;

  const fogCol = scene.renderSettings.fogColor;
  threeScene.fog = new THREE.FogExp2(
    new THREE.Color(fogCol[0], fogCol[1], fogCol[2]),
    scene.renderSettings.fogDensity
  );

  const camera = new THREE.PerspectiveCamera(
    scene.camera.fov,
    window.innerWidth / window.innerHeight,
    scene.camera.near,
    scene.camera.far
  );

  const amb = scene.renderSettings.ambientLight;
  threeScene.add(new THREE.AmbientLight(new THREE.Color(amb[0], amb[1], amb[2]), 0.55));
  threeScene.add(new THREE.HemisphereLight(0xcbeeff, 0x4b6b3b, 0.35));

  const lCol = scene.light.color;
  const dirLight = new THREE.DirectionalLight(
    new THREE.Color(lCol[0], lCol[1], lCol[2]),
    scene.light.intensity * 6.5
  );
  const lRot = uQuat(...scene.light.rotation);
  const lightDir = new THREE.Vector3(0, 0, -1).applyQuaternion(lRot).normalize();
  dirLight.position.copy(lightDir).multiplyScalar(250);
  dirLight.castShadow = true;
  dirLight.shadow.mapSize.set(4096, 4096);
  dirLight.shadow.camera.near = 50;
  dirLight.shadow.camera.far = 450;
  const sBounds = 25;
  dirLight.shadow.camera.left = -sBounds;
  dirLight.shadow.camera.right = sBounds;
  dirLight.shadow.camera.top = sBounds;
  dirLight.shadow.camera.bottom = -sBounds;
  dirLight.shadow.bias = -0.00015;
  dirLight.shadow.normalBias = 0.04;
  threeScene.add(dirLight);
  threeScene.add(dirLight.target);

  const texLoader = new THREE.TextureLoader();
  const loadTex = (name, repeat = 1) => {
    const t = texLoader.load(`./assets/textures/${encodeURIComponent(name)}`);
    t.colorSpace = THREE.SRGBColorSpace;
    t.wrapS = THREE.RepeatWrapping;
    t.wrapT = THREE.RepeatWrapping;
    if (repeat !== 1) t.repeat.set(repeat, repeat);
    return t;
  };

  const terrainMesh = buildTerrainMesh(
    heightsBytes,
    terrainInfo,
    texLoader.load("./assets/terrain_splat.png"),
    loadTex("Grass (Hill).png"),
    loadTex("Cliff (Layered Rock).png")
  );
  terrainMesh.receiveShadow = true;
  threeScene.add(terrainMesh);

  const grassSystem = buildGrassSystem(
    threeScene,
    heightsBytes,
    new Uint8Array(grassBuf),
    terrainInfo,
    loadTex("Grass.png")
  );

  buildPalmTrees(
    threeScene,
    palmData,
    terrainInfo,
    loadTex("PalmBark.png"),
    loadTex("PalmBranch.png")
  );

  const horseTex = loadTex("Horse_D.png");

  const ballGeo = new THREE.SphereGeometry(scene.sphereStart.radius, 32, 24);
  const ballMat = new THREE.MeshLambertMaterial({ map: horseTex });
  const ballMesh = new THREE.Mesh(ballGeo, ballMat);
  ballMesh.scale.set(...scene.sphereStart.scale);
  ballMesh.castShadow = true;
  ballMesh.receiveShadow = true;
  threeScene.add(ballMesh);

  const horseObj = buildHorse(horseData, horseTex, scene.horseVisualOffset);
  threeScene.add(horseObj.root);

  let kbMask = 0;
  let touchMask = 0;
  const keyMap = { KeyW: 1, KeyS: 2, KeyA: 4, KeyD: 8 };
  const wasdMask = keyMap.KeyW | keyMap.KeyS | keyMap.KeyA | keyMap.KeyD;

  function syncMobileControls() {
    const enabled = Boolean(mobileToggle && mobileToggle.checked);
    if (mobileControlsEl) {
      mobileControlsEl.hidden = !enabled;
    }
    if (!enabled) {
      touchMask = 0;
    }
  }

  if (mobileToggle) {
    mobileToggle.addEventListener("change", syncMobileControls);
    syncMobileControls();
  }

  if (mobileControlsEl) {
    const activePointers = new Map();
    const releasePointer = (pointerId) => {
      if (!activePointers.has(pointerId)) return;
      activePointers.delete(pointerId);
      let nextTouchMask = 0;
      for (const bit of activePointers.values()) {
        nextTouchMask |= bit;
      }
      touchMask = nextTouchMask;
    };

    mobileControlsEl.querySelectorAll("[data-key]").forEach((btn) => {
      const bit = keyMap[btn.dataset.key];
      if (!bit) return;

      btn.addEventListener("pointerdown", (e) => {
        if (!mobileToggle || !mobileToggle.checked) return;
        e.preventDefault();
        if (btn.setPointerCapture) {
          try { btn.setPointerCapture(e.pointerId); } catch (_) {}
        }
        activePointers.set(e.pointerId, bit);
        touchMask |= bit;
      });

      btn.addEventListener("pointerup", (e) => releasePointer(e.pointerId));
      btn.addEventListener("pointercancel", (e) => releasePointer(e.pointerId));
      btn.addEventListener("lostpointercapture", (e) => releasePointer(e.pointerId));
      btn.addEventListener("contextmenu", (e) => e.preventDefault());
    });
  }

  window.addEventListener("contextmenu", (e) => e.preventDefault());
  window.addEventListener("keydown", (e) => {
    if (keyMap[e.code]) kbMask |= keyMap[e.code];
  });
  window.addEventListener("keyup", (e) => {
    if (keyMap[e.code]) kbMask &= ~keyMap[e.code];
  });
  window.addEventListener("blur", () => {
    kbMask = 0;
    touchMask = 0;
  });
  window.addEventListener("resize", () => {
    camera.aspect = window.innerWidth / window.innerHeight;
    camera.updateProjectionMatrix();
    renderer.setSize(window.innerWidth, window.innerHeight);
  });
  resetBtn.addEventListener("click", () => bridge.ResetScene());

  const camFlip = new THREE.Quaternion(0, 1, 0, 0);
  let lastTime = performance.now();
  let animTime = 0;
  let lastAnimState = -1;

  function frame(now) {
    const dt = Math.min(0.05, Math.max(0.001, (now - lastTime) / 1000));
    lastTime = now;

    const effectiveTouchMask = mobileToggle && mobileToggle.checked ? (touchMask & wasdMask) : 0;
    const keyMask = kbMask | effectiveTouchMask;

    const stateBytes = bridge.Tick(dt, keyMask);
    const state = new Float32Array(
      stateBytes.buffer,
      stateBytes.byteOffset,
      22
    );

    horseObj.root.position.copy(uPos(state[0], state[1], state[2]));
    horseObj.root.quaternion.copy(uQuat(state[3], state[4], state[5], state[6]));

    dirLight.position.copy(horseObj.root.position).addScaledVector(lightDir, 250);
    dirLight.target.position.copy(horseObj.root.position);
    grassSystem.update(state[0], state[2], now / 1000);

    camera.position.copy(uPos(state[7], state[8], state[9]));
    camera.quaternion
      .copy(uQuat(state[10], state[11], state[12], state[13]))
      .multiply(camFlip);

    ballMesh.position.copy(uPos(state[14], state[15], state[16]));
    ballMesh.quaternion.copy(uQuat(state[17], state[18], state[19], state[20]));

    const animState = state[21] > 0.5 ? 1 : 0;
    if (animState !== lastAnimState) {
      animTime = 0;
      lastAnimState = animState;
    } else {
      animTime += dt;
    }
    horseObj.updateAnimation(animState === 1 ? "Horse_Run" : "Horse_Idle", animTime);

    positionEl.textContent = `Pos: (${state[0].toFixed(1)}, ${state[1].toFixed(1)}, ${state[2].toFixed(1)}) | ${animState ? "Run" : "Idle"}`;

    renderer.render(threeScene, camera);
    requestAnimationFrame(frame);
  }

  requestAnimationFrame(frame);
}

function buildTerrainMesh(heightsBytes, info, splatTex, grassTex, cliffTex) {
  const w = info.width;
  const h = info.height;
  const [wx, wy, wz] = info.worldSize;
  const view = new DataView(heightsBytes.buffer, heightsBytes.byteOffset, heightsBytes.byteLength);

  const vertCount = w * h;
  const positions = new Float32Array(vertCount * 3);
  const uvs = new Float32Array(vertCount * 2);

  for (let ix = 0; ix < w; ix++) {
    for (let iz = 0; iz < h; iz++) {
      const idx = ix * w + iz;
      const raw = view.getUint16(idx * 2, true);
      const y = (raw / 32767) * wy;
      const x = (ix / (w - 1)) * wx;
      const z = (iz / (h - 1)) * wz;
      positions[idx * 3] = -x;
      positions[idx * 3 + 1] = y;
      positions[idx * 3 + 2] = z;

      uvs[idx * 2] = ix / (w - 1);
      uvs[idx * 2 + 1] = iz / (h - 1);
    }
  }

  const indices = new Uint32Array((w - 1) * (h - 1) * 6);
  let p = 0;
  for (let ix = 0; ix < w - 1; ix++) {
    for (let iz = 0; iz < h - 1; iz++) {
      const a = ix * w + iz;
      const b = (ix + 1) * w + iz;
      const c = ix * w + (iz + 1);
      const d = (ix + 1) * w + (iz + 1);
      indices[p++] = a;
      indices[p++] = b;
      indices[p++] = d;
      indices[p++] = a;
      indices[p++] = d;
      indices[p++] = c;
    }
  }

  const geo = new THREE.BufferGeometry();
  geo.setAttribute("position", new THREE.BufferAttribute(positions, 3));
  geo.setAttribute("uv", new THREE.BufferAttribute(uvs, 2));
  geo.setIndex(new THREE.BufferAttribute(indices, 1));
  geo.computeVertexNormals();

  splatTex.wrapS = THREE.ClampToEdgeWrapping;
  splatTex.wrapT = THREE.ClampToEdgeWrapping;

  const mat = new THREE.MeshLambertMaterial({ map: grassTex });
  mat.onBeforeCompile = (shader) => {
    shader.uniforms.uSplat = { value: splatTex };
    shader.uniforms.uGrass = { value: grassTex };
    shader.uniforms.uCliff = { value: cliffTex };
    shader.uniforms.uTile = { value: wx / 15.0 };

    shader.fragmentShader =
      `
      uniform sampler2D uSplat;
      uniform sampler2D uGrass;
      uniform sampler2D uCliff;
      uniform float uTile;
      ` + shader.fragmentShader;

    shader.fragmentShader = shader.fragmentShader.replace(
      "#include <map_fragment>",
      `
      vec4 splat = texture2D(uSplat, vMapUv);
      vec2 tiledUv = vMapUv * uTile;
      vec3 grassCol = texture2D(uGrass, tiledUv).rgb;
      vec3 cliffCol = texture2D(uCliff, tiledUv).rgb;
      float wSum = max(splat.r + splat.g, 0.001);
      diffuseColor.rgb *= (grassCol * splat.r + cliffCol * splat.g) / wSum;
      `
    );
  };

  return new THREE.Mesh(geo, mat);
}

function buildGrassSystem(threeScene, heightsBytes, grassGrid, info, grassTex) {
  const w = info.width;
  const [wx, wy, wz] = info.worldSize;
  const gRes = info.grassGridRes || 1024;
  const view = new DataView(heightsBytes.buffer, heightsBytes.byteOffset, heightsBytes.byteLength);

  function sampleHeight(x, z) {
    const fx = Math.max(0, Math.min(1, x / wx)) * (w - 1);
    const fz = Math.max(0, Math.min(1, z / wz)) * (w - 1);
    const x0 = Math.floor(fx);
    const z0 = Math.floor(fz);
    const x1 = Math.min(w - 1, x0 + 1);
    const z1 = Math.min(w - 1, z0 + 1);
    const tx = fx - x0;
    const tz = fz - z0;
    const h00 = (view.getUint16((x0 * w + z0) * 2, true) / 32767) * wy;
    const h10 = (view.getUint16((x1 * w + z0) * 2, true) / 32767) * wy;
    const h01 = (view.getUint16((x0 * w + z1) * 2, true) / 32767) * wy;
    const h11 = (view.getUint16((x1 * w + z1) * 2, true) / 32767) * wy;
    return (h00 + (h10 - h00) * tx) * (1 - tz) + (h01 + (h11 - h01) * tx) * tz;
  }

  const positions = new Float32Array([
    -0.5, 0, 0,  0.5, 0, 0,  0.5, 1, 0,  -0.5, 1, 0,
     0, 0, -0.5, 0, 0, 0.5,  0, 1, 0.5,   0, 1, -0.5,
  ]);
  const normals = new Float32Array([
    0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0,
    0, 1, 0, 0, 1, 0, 0, 1, 0, 0, 1, 0,
  ]);
  const uvs = new Float32Array([
    0, 0, 1, 0, 1, 1, 0, 1,
    0, 0, 1, 0, 1, 1, 0, 1,
  ]);
  const geo = new THREE.BufferGeometry();
  geo.setAttribute("position", new THREE.BufferAttribute(positions, 3));
  geo.setAttribute("normal", new THREE.BufferAttribute(normals, 3));
  geo.setAttribute("uv", new THREE.BufferAttribute(uvs, 2));
  geo.setIndex([0, 1, 2, 0, 2, 3, 4, 5, 6, 4, 6, 7]);

  grassTex.wrapS = THREE.ClampToEdgeWrapping;
  grassTex.wrapT = THREE.ClampToEdgeWrapping;
  const uTime = { value: 0 };
  const mat = new THREE.MeshLambertMaterial({
    map: grassTex,
    alphaTest: 0.5,
    side: THREE.DoubleSide,
  });
  mat.onBeforeCompile = (shader) => {
    shader.uniforms.uTime = uTime;
    shader.vertexShader =
      `uniform float uTime;\n` +
      shader.vertexShader.replace(
        "#include <begin_vertex>",
        `
        #include <begin_vertex>
        if (position.y > 0.1) {
          vec4 wp = instanceMatrix * vec4(position, 1.0);
          float wave = sin(uTime * 2.4 + wp.x * 0.35 + wp.z * 0.25) * 0.18
                     + cos(uTime * 1.3 + wp.z * 0.5) * 0.08;
          transformed.x += wave;
          transformed.z += wave * 0.6;
        }
        `
      );
    shader.fragmentShader = shader.fragmentShader.replace(
      "#include <normal_fragment_begin>",
      "vec3 normal = normalize( vNormal );"
    );
  };

  const maxTufts = 32000;
  const inst = new THREE.InstancedMesh(geo, mat, maxTufts);
  inst.count = 0;
  inst.receiveShadow = true;
  inst.frustumCulled = false;
  threeScene.add(inst);

  const healthy = new THREE.Color(0.263, 0.976, 0.165);
  const dry = new THREE.Color(0.804, 0.737, 0.102);
  const tmpCol = new THREE.Color();
  const dummy = new THREE.Object3D();

  let lastCx = -9999;
  let lastCz = -9999;

  function hash(a, b) {
    let n = Math.sin(a * 127.1 + b * 311.7) * 43758.5453;
    return n - Math.floor(n);
  }

  function update(hx, hz, timeSec) {
    uTime.value = timeSec;
    if ((hx - lastCx) * (hx - lastCx) + (hz - lastCz) * (hz - lastCz) < 25) return;
    lastCx = hx;
    lastCz = hz;

    const radius = 75;
    const minGx = Math.max(0, Math.floor(((hx - radius) / wx) * gRes));
    const maxGx = Math.min(gRes - 1, Math.ceil(((hx + radius) / wx) * gRes));
    const minGz = Math.max(0, Math.floor(((hz - radius) / wz) * gRes));
    const maxGz = Math.min(gRes - 1, Math.ceil(((hz + radius) / wz) * gRes));

    let count = 0;
    const cellW = wx / gRes;
    const cellZ = wz / gRes;

    for (let gz = minGz; gz <= maxGz && count < maxTufts; gz++) {
      for (let gx = minGx; gx <= maxGx && count < maxTufts; gx++) {
        const density = grassGrid[gz * gRes + gx];
        if (density === 0) continue;

        const tufts = Math.ceil(density * 0.75);
        for (let k = 0; k < tufts && count < maxTufts; k++) {
          const rx = hash(gx * 3 + k, gz * 5 + 1);
          const rz = hash(gx * 7 + 2, gz * 11 + k);
          const worldX = (gx + rx) * cellW;
          const worldZ = (gz + rz) * cellZ;
          const dx = worldX - hx;
          const dz = worldZ - hz;
          if (dx * dx + dz * dz > radius * radius) continue;

          const worldY = sampleHeight(worldX, worldZ);
          const hScale = 1.0 + hash(gx + k, gz) * 0.9;
          const wScale = 1.0 + hash(gx, gz + k) * 0.9;

          dummy.position.set(-worldX, worldY - 0.08, worldZ);
          dummy.rotation.set(0, hash(gx * 13, gz * 17 + k) * Math.PI * 2, 0);
          dummy.scale.set(wScale, hScale, wScale);
          dummy.updateMatrix();
          inst.setMatrixAt(count, dummy.matrix);

          tmpCol.lerpColors(healthy, dry, hash(gx * 19, gz * 23));
          inst.setColorAt(count, tmpCol);
          count++;
        }
      }
    }

    inst.count = count;
    inst.instanceMatrix.needsUpdate = true;
    if (inst.instanceColor) inst.instanceColor.needsUpdate = true;
  }

  return { update };
}

function buildPalmTrees(threeScene, palmData, terrainInfo, barkTex, branchTex) {
  const vCount = palmData.vertexCount;
  const pos = new Float32Array(vCount * 3);
  const norm = new Float32Array(vCount * 3);
  const uv = new Float32Array(vCount * 2);

  for (let i = 0; i < vCount; i++) {
    pos[i * 3] = -palmData.positions[i * 3];
    pos[i * 3 + 1] = palmData.positions[i * 3 + 1];
    pos[i * 3 + 2] = palmData.positions[i * 3 + 2];

    norm[i * 3] = -palmData.normals[i * 3];
    norm[i * 3 + 1] = palmData.normals[i * 3 + 1];
    norm[i * 3 + 2] = palmData.normals[i * 3 + 2];

    uv[i * 2] = palmData.uvs[i * 2];
    uv[i * 2 + 1] = palmData.uvs[i * 2 + 1];
  }

  const indices = [];
  for (let i = 0; i < palmData.indices.length; i += 3) {
    indices.push(palmData.indices[i], palmData.indices[i + 2], palmData.indices[i + 1]);
  }

  const geo = new THREE.BufferGeometry();
  geo.setAttribute("position", new THREE.BufferAttribute(pos, 3));
  geo.setAttribute("normal", new THREE.BufferAttribute(norm, 3));
  geo.setAttribute("uv", new THREE.BufferAttribute(uv, 2));
  geo.setIndex(indices);
  for (const sm of palmData.submeshes) {
    geo.addGroup(sm.firstIndex, sm.indexCount, palmData.submeshes.indexOf(sm));
  }

  const mats = [
    new THREE.MeshLambertMaterial({ map: barkTex }),
    new THREE.MeshLambertMaterial({ map: branchTex, alphaTest: 0.4, side: THREE.DoubleSide }),
  ];

  const trees = terrainInfo.trees;
  const [wx, wy, wz] = terrainInfo.worldSize;
  const inst = new THREE.InstancedMesh(geo, mats, trees.length);
  inst.castShadow = true;
  const dummy = new THREE.Object3D();

  for (let i = 0; i < trees.length; i++) {
    const t = trees[i];
    dummy.position.set(-t.pos[0] * wx, t.pos[1] * wy, t.pos[2] * wz);
    dummy.rotation.set(0, t.rot, 0);
    dummy.scale.set(t.w, t.h, t.w);
    dummy.updateMatrix();
    inst.setMatrixAt(i, dummy.matrix);
  }
  inst.instanceMatrix.needsUpdate = true;
  threeScene.add(inst);
}

function buildHorse(horseData, horseTex, visualOffset) {
  const vCount = horseData.vertexCount;
  const pos = new Float32Array(vCount * 3);
  const norm = new Float32Array(vCount * 3);
  const uv = new Float32Array(vCount * 2);

  for (let i = 0; i < vCount; i++) {
    pos[i * 3] = -horseData.positions[i * 3];
    pos[i * 3 + 1] = horseData.positions[i * 3 + 1];
    pos[i * 3 + 2] = horseData.positions[i * 3 + 2];

    norm[i * 3] = -horseData.normals[i * 3];
    norm[i * 3 + 1] = horseData.normals[i * 3 + 1];
    norm[i * 3 + 2] = horseData.normals[i * 3 + 2];

    uv[i * 2] = horseData.uvs[i * 2];
    uv[i * 2 + 1] = horseData.uvs[i * 2 + 1];
  }

  const indices = [];
  for (let i = 0; i < horseData.indices.length; i += 3) {
    indices.push(horseData.indices[i], horseData.indices[i + 2], horseData.indices[i + 1]);
  }

  const geo = new THREE.BufferGeometry();
  geo.setAttribute("position", new THREE.BufferAttribute(pos, 3));
  geo.setAttribute("normal", new THREE.BufferAttribute(norm, 3));
  geo.setAttribute("uv", new THREE.BufferAttribute(uv, 2));
  geo.setAttribute("skinIndex", new THREE.Uint16BufferAttribute(horseData.skinIndices, 4));
  geo.setAttribute("skinWeight", new THREE.Float32BufferAttribute(horseData.skinWeights, 4));
  geo.setIndex(indices);

  const bones = [];
  const boneByPath = new Map();
  const boneInverses = [];

  for (let i = 0; i < horseData.bones.length; i++) {
    const b = horseData.bones[i];
    const bone = new THREE.Bone();
    bone.name = b.name;
    bone.position.copy(uPos(...b.pos));
    bone.quaternion.copy(uQuat(...b.rot));
    bone.scale.set(...b.scl);
    bones.push(bone);
    boneByPath.set(b.path, bone);

    const m = horseData.bindPoses[i];
    const inv = new THREE.Matrix4();
    inv.set(
      m[0], -m[1], -m[2], -m[3],
      -m[4], m[5], m[6], m[7],
      -m[8], m[9], m[10], m[11],
      -m[12], m[13], m[14], m[15]
    );
    boneInverses.push(inv);
  }

  const root = new THREE.Group();
  const visualGroup = new THREE.Group();
  visualGroup.position.copy(uPos(...visualOffset));
  root.add(visualGroup);

  const rootBone = new THREE.Bone();
  rootBone.name = "Root";
  boneByPath.set("Root", rootBone);
  visualGroup.add(rootBone);

  for (let i = 0; i < horseData.bones.length; i++) {
    const pIdx = horseData.bones[i].parent;
    if (pIdx >= 0) {
      bones[pIdx].add(bones[i]);
    } else {
      rootBone.add(bones[i]);
    }
  }

  const mat = new THREE.MeshLambertMaterial({ map: horseTex });
  const mesh = new THREE.SkinnedMesh(geo, mat);
  mesh.castShadow = true;
  mesh.receiveShadow = true;
  mesh.add(rootBone);
  const skeleton = new THREE.Skeleton(bones, boneInverses);
  mesh.bind(skeleton);
  visualGroup.add(mesh);

  const qA = new THREE.Quaternion();
  const qB = new THREE.Quaternion();
  const vA = new THREE.Vector3();
  const vB = new THREE.Vector3();

  function sampleKeys(keys, t, isQuat, outVecOrQuat) {
    if (!keys || keys.length === 0) return;
    if (keys.length === 1 || t <= keys[0].t) {
      const v = keys[0].v;
      if (isQuat) outVecOrQuat.copy(uQuat(v[0], v[1], v[2], v[3]));
      else outVecOrQuat.copy(uPos(v[0], v[1], v[2]));
      return;
    }
    const last = keys[keys.length - 1];
    if (t >= last.t) {
      const v = last.v;
      if (isQuat) outVecOrQuat.copy(uQuat(v[0], v[1], v[2], v[3]));
      else outVecOrQuat.copy(uPos(v[0], v[1], v[2]));
      return;
    }
    for (let i = 0; i < keys.length - 1; i++) {
      if (t >= keys[i].t && t <= keys[i + 1].t) {
        const alpha = (t - keys[i].t) / Math.max(1e-6, keys[i + 1].t - keys[i].t);
        const a = keys[i].v;
        const b = keys[i + 1].v;
        if (isQuat) {
          qA.copy(uQuat(a[0], a[1], a[2], a[3]));
          qB.copy(uQuat(b[0], b[1], b[2], b[3]));
          outVecOrQuat.slerpQuaternions(qA, qB, alpha);
        } else {
          vA.copy(uPos(a[0], a[1], a[2]));
          vB.copy(uPos(b[0], b[1], b[2]));
          outVecOrQuat.lerpVectors(vA, vB, alpha);
        }
        return;
      }
    }
  }

  function updateAnimation(clipName, time) {
    const clip = horseData.animations[clipName];
    if (!clip) return;
    const t = clip.duration > 0 ? time % clip.duration : 0;
    for (const [path, keys] of Object.entries(clip.rotations)) {
      const bone = boneByPath.get(path);
      if (bone) sampleKeys(keys, t, true, bone.quaternion);
    }
    for (const [path, keys] of Object.entries(clip.positions)) {
      const bone = boneByPath.get(path);
      if (bone) sampleKeys(keys, t, false, bone.position);
    }
  }

  return { root, updateAnimation };
}

main().catch((err) => {
  console.error(err);
  alert("Error: " + err.message);
});