import React, { useEffect, useRef } from 'react';
import * as THREE from 'three';
import { useTheme } from '../../contexts/ThemeContext';

function createRadialGlowTexture(stops: Array<[number, string]>): THREE.CanvasTexture {
  const canvas = document.createElement('canvas');
  canvas.width = 128;
  canvas.height = 128;
  const ctx = canvas.getContext('2d');
  if (ctx) {
    const grad = ctx.createRadialGradient(64, 64, 2, 64, 64, 64);
    stops.forEach(([offset, color]) => grad.addColorStop(offset, color));
    ctx.fillStyle = grad;
    ctx.fillRect(0, 0, 128, 128);
  }
  const tex = new THREE.CanvasTexture(canvas);
  tex.needsUpdate = true;
  return tex;
}

function createMoonSurfaceTexture(): THREE.CanvasTexture {
  const canvas = document.createElement('canvas');
  canvas.width = 256;
  canvas.height = 256;
  const ctx = canvas.getContext('2d');
  if (ctx) {
    const base = ctx.createRadialGradient(96, 96, 20, 128, 128, 140);
    base.addColorStop(0, '#ffffff');
    base.addColorStop(0.6, '#e2e8f0');
    base.addColorStop(1, '#94a3b8');
    ctx.fillStyle = base;
    ctx.fillRect(0, 0, 256, 256);

    // Realistic lunar maria & craters
    const craters: Array<[number, number, number, number]> = [
      [78, 86, 28, 0.16],
      [155, 72, 22, 0.14],
      [130, 145, 34, 0.18],
      [65, 160, 18, 0.15],
      [188, 138, 24, 0.13],
      [112, 58, 14, 0.12],
      [165, 188, 16, 0.14],
      [96, 120, 10, 0.12],
      [148, 110, 12, 0.1],
    ];
    craters.forEach(([cx, cy, r, alpha]) => {
      const g = ctx.createRadialGradient(cx - r * 0.2, cy - r * 0.2, r * 0.1, cx, cy, r);
      g.addColorStop(0, `rgba(100, 116, 139, ${alpha})`);
      g.addColorStop(0.85, `rgba(71, 85, 105, ${alpha * 0.8})`);
      g.addColorStop(1, 'rgba(226, 232, 240, 0.08)');
      ctx.fillStyle = g;
      ctx.beginPath();
      ctx.arc(cx, cy, r, 0, Math.PI * 2);
      ctx.fill();
    });
  }
  const tex = new THREE.CanvasTexture(canvas);
  tex.colorSpace = THREE.SRGBColorSpace;
  tex.needsUpdate = true;
  return tex;
}

function createSunSurfaceTexture(): THREE.CanvasTexture {
  const canvas = document.createElement('canvas');
  canvas.width = 256;
  canvas.height = 256;
  const ctx = canvas.getContext('2d');
  if (ctx) {
    const grad = ctx.createRadialGradient(112, 112, 15, 128, 128, 135);
    grad.addColorStop(0, '#ffffff');
    grad.addColorStop(0.35, '#fef08a');
    grad.addColorStop(0.75, '#facc15');
    grad.addColorStop(1, '#f59e0b');
    ctx.fillStyle = grad;
    ctx.fillRect(0, 0, 256, 256);
  }
  const tex = new THREE.CanvasTexture(canvas);
  tex.colorSpace = THREE.SRGBColorSpace;
  tex.needsUpdate = true;
  return tex;
}

function createSkyGradientTexture(isDark: boolean): THREE.CanvasTexture {
  const canvas = document.createElement('canvas');
  canvas.width = 16;
  canvas.height = 256;
  const ctx = canvas.getContext('2d');
  if (ctx) {
    const grad = ctx.createLinearGradient(0, 0, 0, 256);
    if (isDark) {
      grad.addColorStop(0, '#02080d');
      grad.addColorStop(0.45, '#041c18');
      grad.addColorStop(0.82, '#083329');
      grad.addColorStop(1, '#0d4a39');
    } else {
      grad.addColorStop(0, '#bae6fd');
      grad.addColorStop(0.42, '#d1fae5');
      grad.addColorStop(0.78, '#ecfdf5');
      grad.addColorStop(1, '#fef9c3');
    }
    ctx.fillStyle = grad;
    ctx.fillRect(0, 0, 16, 256);
  }
  const tex = new THREE.CanvasTexture(canvas);
  tex.colorSpace = THREE.SRGBColorSpace;
  tex.needsUpdate = true;
  return tex;
}

function createOrganicFoliageGeometry(radius: number, seed: number): THREE.BufferGeometry {
  const geo = new THREE.IcosahedronGeometry(radius, 3);
  const pos = geo.attributes.position;
  for (let i = 0; i < pos.count; i++) {
    const x = pos.getX(i);
    const y = pos.getY(i);
    const z = pos.getZ(i);
    const noise =
      1 +
      0.13 * Math.sin(x * 3.4 + seed) * Math.cos(y * 2.9 + seed) +
      0.08 * Math.sin(z * 4.5 + seed * 1.6);
    pos.setXYZ(i, x * noise, y * noise * 0.86, z * noise);
  }
  geo.computeVertexNormals();
  return geo;
}

export const BotanicalForestBackground = React.memo(function BotanicalForestBackground() {
  const mountRef = useRef<HTMLDivElement>(null);
  const { theme } = useTheme();
  const isDark = theme === 'dark';

  useEffect(() => {
    if (typeof window === 'undefined') return;
    if (typeof window.matchMedia === 'function' && window.matchMedia('(prefers-reduced-motion: reduce)').matches) return;

    const container = mountRef.current;
    if (!container) return;

    let renderer: THREE.WebGLRenderer;
    try {
      renderer = new THREE.WebGLRenderer({
        alpha: true,
        antialias: true,
        powerPreference: 'low-power',
      });
    } catch {
      return;
    }

    const width = container.clientWidth || window.innerWidth;
    const height = container.clientHeight || window.innerHeight;

    renderer.setSize(width, height);
    renderer.setPixelRatio(Math.min(window.devicePixelRatio || 1, 1.25));
    renderer.toneMapping = THREE.ACESFilmicToneMapping;
    renderer.toneMappingExposure = isDark ? 1.08 : 1.1;
    container.appendChild(renderer.domElement);

    const scene = new THREE.Scene();
    const skyTex = createSkyGradientTexture(isDark);
    scene.background = skyTex;
    scene.fog = new THREE.FogExp2(isDark ? 0x06231c : 0xdcfce7, 0.025);

    const camera = new THREE.PerspectiveCamera(46, width / height, 0.1, 120);
    camera.position.set(0, 2.3, 14.5);
    camera.lookAt(0, 2.2, 0);

    // Lighting
    const hemiLight = new THREE.HemisphereLight(
      isDark ? 0x99f6e4 : 0xfffbeb,
      isDark ? 0x022c22 : 0x047857,
      isDark ? 0.95 : 1.4
    );
    scene.add(hemiLight);

    const celestialLight = new THREE.DirectionalLight(
      isDark ? 0xa5f3fc : 0xfef08a,
      isDark ? 1.6 : 2.6
    );
    celestialLight.position.set(8.5, 11, -10);
    scene.add(celestialLight);

    // 1. Realistic Sun (Light) or Cratered Moon (Dark) on Top-Right Sky
    const celestialGroup = new THREE.Group();
    const targetX = 9.2;
    const targetY = 9.2;
    const startY = -0.5;
    celestialGroup.position.set(targetX, startY, -20);

    const orbTex = isDark ? createMoonSurfaceTexture() : createSunSurfaceTexture();
    const orbGeo = new THREE.SphereGeometry(isDark ? 1.85 : 2.15, 40, 40);
    const orbMat = new THREE.MeshBasicMaterial({
      map: orbTex,
    });
    const orbMesh = new THREE.Mesh(orbGeo, orbMat);
    celestialGroup.add(orbMesh);

    const haloTex = createRadialGlowTexture(
      isDark
        ? [
            [0, 'rgba(241, 245, 249, 0.95)'],
            [0.24, 'rgba(110, 231, 183, 0.48)'],
            [0.58, 'rgba(16, 185, 129, 0.15)'],
            [1, 'rgba(0, 0, 0, 0)'],
          ]
        : [
            [0, 'rgba(254, 240, 138, 0.65)'],
            [0.25, 'rgba(253, 224, 71, 0.28)'],
            [0.6, 'rgba(251, 191, 36, 0.08)'],
            [1, 'rgba(0, 0, 0, 0)'],
          ]
    );
    const haloMat = new THREE.SpriteMaterial({
      map: haloTex,
      transparent: true,
      blending: THREE.AdditiveBlending,
      depthWrite: false,
    });
    const haloSprite = new THREE.Sprite(haloMat);
    haloSprite.scale.set(isDark ? 14 : 11, isDark ? 14 : 11, 1);
    celestialGroup.add(haloSprite);

    const outerBloomMat = new THREE.SpriteMaterial({
      map: haloTex,
      transparent: true,
      opacity: isDark ? 0.42 : 0.22,
      blending: THREE.AdditiveBlending,
      depthWrite: false,
    });
    const outerBloom = new THREE.Sprite(outerBloomMat);
    outerBloom.scale.set(isDark ? 24 : 17, isDark ? 24 : 17, 1);
    celestialGroup.add(outerBloom);
    scene.add(celestialGroup);

    // 2. Twinkling Stars in Dark Mode
    let starsGeo: THREE.BufferGeometry | null = null;
    let starsMat: THREE.PointsMaterial | null = null;
    if (isDark) {
      const starCount = 130;
      starsGeo = new THREE.BufferGeometry();
      const starPos = new Float32Array(starCount * 3);
      for (let i = 0; i < starCount; i++) {
        starPos[i * 3] = (Math.random() - 0.5) * 52;
        starPos[i * 3 + 1] = Math.random() * 14 + 1.5;
        starPos[i * 3 + 2] = -22 - Math.random() * 16;
      }
      starsGeo.setAttribute('position', new THREE.BufferAttribute(starPos, 3));
      starsMat = new THREE.PointsMaterial({
        color: 0xe2e8f0,
        size: 0.13,
        transparent: true,
        opacity: 0.78,
      });
      scene.add(new THREE.Points(starsGeo, starsMat));
    }

    // 3. Rolling Meadow Hills
    const hillGeo = new THREE.PlaneGeometry(66, 34, 36, 18);
    hillGeo.rotateX(-Math.PI / 2);
    const hillPos = hillGeo.attributes.position;
    for (let i = 0; i < hillPos.count; i++) {
      const x = hillPos.getX(i);
      const z = hillPos.getZ(i);
      const y =
        Math.sin(x * 0.15) * 1.0 +
        Math.cos(z * 0.22) * 0.6 +
        Math.sin((x - z) * 0.1) * 0.35 -
        1.5;
      hillPos.setY(i, y);
    }
    hillGeo.computeVertexNormals();

    const hillMat = new THREE.MeshStandardMaterial({
      color: isDark ? 0x064e3b : 0x34d399,
      roughness: 0.95,
      metalness: 0.0,
    });
    const hillMesh = new THREE.Mesh(hillGeo, hillMat);
    hillMesh.position.set(0, -1.8, -6);
    scene.add(hillMesh);

    // 4. Wind-Swaying 3D Grass Field (1,100 blades in 1 single InstancedMesh draw call!)
    const grassCount = 1100;
    const bladeGeo = new THREE.ConeGeometry(0.055, 0.75, 3);
    bladeGeo.translate(0, 0.375, 0);
    const bladeMat = new THREE.MeshStandardMaterial({
      color: isDark ? 0x10b981 : 0x22c55e,
      roughness: 0.85,
    });
    const grassMesh = new THREE.InstancedMesh(bladeGeo, bladeMat, grassCount);
    const grassData: Array<{ x: number; y: number; z: number; scale: number; phase: number }> = [];
    const dummy = new THREE.Object3D();

    for (let i = 0; i < grassCount; i++) {
      const x = (Math.random() - 0.5) * 32;
      const z = -1 - Math.random() * 14;
      const hillY =
        Math.sin(x * 0.15) * 1.0 +
        Math.cos((z + 6) * 0.22) * 0.6 +
        Math.sin((x - (z + 6)) * 0.1) * 0.35 -
        3.3;
      const scale = 0.7 + Math.random() * 0.9;
      grassData.push({ x, y: hillY, z, scale, phase: x * 0.35 + z * 0.25 });
      dummy.position.set(x, hillY, z);
      dummy.scale.setScalar(scale);
      dummy.updateMatrix();
      grassMesh.setMatrixAt(i, dummy.matrix);
    }
    grassMesh.instanceMatrix.needsUpdate = true;
    scene.add(grassMesh);

    // 5. Majestic Ancient Banyan Tree ("Cây Đại Thụ") + Flanking Background Trees
    const trunkMat = new THREE.MeshStandardMaterial({
      color: isDark ? 0x292524 : 0x4a2e16,
      roughness: 0.94,
    });

    const leafPalette = isDark
      ? [0x065f46, 0x047857, 0x059669, 0x0d9488]
      : [0x14532d, 0x15803d, 0x16a34a, 0x22c55e];

    const leafMats = leafPalette.map(
      (color) =>
        new THREE.MeshStandardMaterial({
          color,
          roughness: 0.84,
          metalness: 0.02,
        })
    );

    const foliageGeos = [
      createOrganicFoliageGeometry(1.15, 1.1),
      createOrganicFoliageGeometry(0.95, 2.4),
      createOrganicFoliageGeometry(0.8, 3.7),
    ];

    const trees: Array<{ group: THREE.Group; phase: number; speed: number }> = [];

    // Grand Ancient Banyan Tree centerpiece (wide umbrella canopy)
    const banyanGroup = new THREE.Group();
    const mainTrunkGeo = new THREE.CylinderGeometry(0.55, 1.15, 3.4, 12);
    const mainTrunk = new THREE.Mesh(mainTrunkGeo, trunkMat);
    mainTrunk.position.y = 1.5;
    banyanGroup.add(mainTrunk);

    // Gnarled buttress roots
    const rootGeo = new THREE.CylinderGeometry(0.18, 0.45, 1.6, 7);
    [-0.75, -0.3, 0.35, 0.8].forEach((rx, rIdx) => {
      const root = new THREE.Mesh(rootGeo, trunkMat);
      root.position.set(rx, 0.45, rIdx % 2 === 0 ? 0.35 : -0.3);
      root.rotation.z = -rx * 0.45;
      banyanGroup.add(root);
    });

    // Wide spreading horizontal boughs
    const boughGeo = new THREE.CylinderGeometry(0.16, 0.36, 4.4, 8);
    const boughSpecs: Array<[number, number, number, number, number]> = [
      [-1.9, 3.2, 0.1, 1.05, 0.15],
      [1.95, 3.25, -0.1, -1.02, -0.15],
      [-1.1, 3.5, 0.9, 0.65, 0.55],
      [1.2, 3.55, -0.8, -0.68, -0.5],
      [0.0, 3.6, 0.0, 0.08, 0.0],
    ];
    boughSpecs.forEach(([bx, by, bz, rz, rx]) => {
      const bough = new THREE.Mesh(boughGeo, trunkMat);
      bough.position.set(bx, by, bz);
      bough.rotation.set(rx, 0, rz);
      banyanGroup.add(bough);
    });

    // Lush wide umbrella canopy (20 layered organic foliage clusters)
    const banyanCanopy: Array<[number, number, number, number]> = [
      [0, 5.1, 0, 1.75],
      [-1.8, 4.8, 0.3, 1.55],
      [1.85, 4.85, -0.25, 1.55],
      [-3.4, 4.3, 0.2, 1.35],
      [3.45, 4.35, -0.2, 1.35],
      [-4.6, 3.85, 0.0, 1.1],
      [4.65, 3.9, 0.1, 1.1],
      [-0.9, 5.45, -0.5, 1.35],
      [0.95, 5.4, 0.5, 1.35],
      [-2.6, 5.0, -0.6, 1.25],
      [2.65, 5.05, 0.6, 1.25],
      [0, 5.75, 0.2, 1.2],
      [-1.5, 4.35, 1.1, 1.15],
      [1.55, 4.4, -1.05, 1.15],
      [-3.0, 4.0, 0.95, 1.05],
      [3.05, 4.05, -0.95, 1.05],
    ];
    banyanCanopy.forEach(([cx, cy, cz, cs], cIdx) => {
      const geo = foliageGeos[cIdx % foliageGeos.length];
      const mat = leafMats[cIdx % leafMats.length];
      const puff = new THREE.Mesh(geo, mat);
      puff.position.set(cx, cy, cz);
      puff.scale.set(cs * 1.15, cs * 0.72, cs * 1.05);
      banyanGroup.add(puff);
    });

    banyanGroup.position.set(-0.6, -2.5, -9.5);
    banyanGroup.scale.setScalar(1.05);
    scene.add(banyanGroup);
    trees.push({ group: banyanGroup, phase: 0.2, speed: 0.35 });

    // Distant flanking trees for depth
    const trunkGeo = new THREE.CylinderGeometry(0.08, 0.2, 2.0, 7);
    const branchGeo = new THREE.CylinderGeometry(0.035, 0.065, 1.05, 6);
    const distantSpecs: Array<[number, number, number, number]> = [
      [-11.2, -2.4, -7.5, 1.15],
      [-8.2, -2.3, -12.0, 1.25],
      [8.5, -2.2, -11.5, 1.3],
      [11.4, -2.4, -7.0, 1.15],
    ];
    const smallOffsets: Array<[number, number, number, number]> = [
      [0, 2.4, 0, 1.0],
      [-0.7, 2.05, 0.2, 0.8],
      [0.72, 2.1, -0.2, 0.82],
      [0.1, 2.95, 0.1, 0.75],
    ];

    distantSpecs.forEach(([x, y, z, scale], idx) => {
      const group = new THREE.Group();
      const trunk = new THREE.Mesh(trunkGeo, trunkMat);
      trunk.position.y = 1.0;
      group.add(trunk);

      const b1 = new THREE.Mesh(branchGeo, trunkMat);
      b1.position.set(-0.3, 1.55, 0);
      b1.rotation.z = 0.55;
      group.add(b1);

      smallOffsets.forEach(([cx, cy, cz, cs], cIdx) => {
        const puff = new THREE.Mesh(
          foliageGeos[(idx + cIdx) % foliageGeos.length],
          leafMats[(idx + cIdx) % leafMats.length]
        );
        puff.position.set(cx, cy, cz);
        puff.scale.setScalar(cs);
        group.add(puff);
      });

      group.position.set(x, y, z);
      group.scale.setScalar(scale);
      scene.add(group);
      trees.push({ group, phase: (idx + 1) * 1.2, speed: 0.45 + (idx % 2) * 0.12 });
    });

    // 6. Soft Glowing Fireflies / Morning Pollen
    const particleTex = createRadialGlowTexture(
      isDark
        ? [
            [0, 'rgba(167, 243, 208, 1)'],
            [0.4, 'rgba(52, 211, 153, 0.45)'],
            [1, 'rgba(0, 0, 0, 0)'],
          ]
        : [
            [0, 'rgba(255, 255, 255, 1)'],
            [0.4, 'rgba(254, 240, 138, 0.55)'],
            [1, 'rgba(0, 0, 0, 0)'],
          ]
    );
    const particleCount = 65;
    const pGeo = new THREE.BufferGeometry();
    const pPositions = new Float32Array(particleCount * 3);
    const pSpeeds = new Float32Array(particleCount);

    for (let i = 0; i < particleCount; i++) {
      pPositions[i * 3] = (Math.random() - 0.5) * 26;
      pPositions[i * 3 + 1] = Math.random() * 10 - 2;
      pPositions[i * 3 + 2] = (Math.random() - 0.5) * 12 - 2;
      pSpeeds[i] = 0.12 + Math.random() * 0.2;
    }
    pGeo.setAttribute('position', new THREE.BufferAttribute(pPositions, 3));

    const pMat = new THREE.PointsMaterial({
      map: particleTex,
      size: isDark ? 0.42 : 0.34,
      transparent: true,
      opacity: isDark ? 0.88 : 0.72,
      blending: THREE.AdditiveBlending,
      depthWrite: false,
    });
    scene.add(new THREE.Points(pGeo, pMat));

    const handleResize = () => {
      if (!container) return;
      const w = container.clientWidth || window.innerWidth;
      const h = container.clientHeight || window.innerHeight;
      camera.aspect = w / h;
      camera.updateProjectionMatrix();
      renderer.setSize(w, h);
    };
    window.addEventListener('resize', handleResize);

    let animId = 0;
    const startTime = performance.now();

    const animate = (now: number) => {
      animId = requestAnimationFrame(animate);
      if (document.hidden) return;

      const t = (now - startTime) * 0.001;

      // Smoothly rise Sun / Moon & gentle dreamy glow pulse
      celestialGroup.position.y += (targetY - celestialGroup.position.y) * 0.035;
      orbMesh.rotation.y = t * 0.04;
      const pulse = 1 + Math.sin(t * 1.3) * 0.055;
      haloSprite.scale.set((isDark ? 14 : 11) * pulse, (isDark ? 14 : 11) * pulse, 1);
      outerBloom.scale.set((isDark ? 24 : 17) * pulse, (isDark ? 24 : 17) * pulse, 1);

      // Wind-swaying trees
      for (let i = 0; i < trees.length; i++) {
        const tree = trees[i];
        tree.group.rotation.z = Math.sin(t * tree.speed + tree.phase) * 0.025;
      }

      // Wind-swaying grass field
      for (let i = 0; i < grassCount; i++) {
        const g = grassData[i];
        dummy.position.set(g.x, g.y, g.z);
        dummy.rotation.z = Math.sin(t * 1.8 + g.phase) * 0.22;
        dummy.scale.setScalar(g.scale);
        dummy.updateMatrix();
        grassMesh.setMatrixAt(i, dummy.matrix);
      }
      grassMesh.instanceMatrix.needsUpdate = true;

      const arr = pGeo.attributes.position.array as Float32Array;
      for (let i = 0; i < particleCount; i++) {
        arr[i * 3 + 1] += pSpeeds[i] * 0.01;
        arr[i * 3] += Math.sin(t * 0.5 + i) * 0.003;
        if (arr[i * 3 + 1] > 8.5) {
          arr[i * 3 + 1] = -2;
        }
      }
      pGeo.attributes.position.needsUpdate = true;

      renderer.render(scene, camera);
    };
    animId = requestAnimationFrame(animate);

    return () => {
      cancelAnimationFrame(animId);
      window.removeEventListener('resize', handleResize);
      skyTex.dispose();
      orbTex.dispose();
      orbGeo.dispose();
      orbMat.dispose();
      haloTex.dispose();
      haloMat.dispose();
      outerBloomMat.dispose();
      starsGeo?.dispose();
      starsMat?.dispose();
      hillGeo.dispose();
      hillMat.dispose();
      bladeGeo.dispose();
      bladeMat.dispose();
      grassMesh.dispose();
      mainTrunkGeo.dispose();
      rootGeo.dispose();
      boughGeo.dispose();
      trunkGeo.dispose();
      branchGeo.dispose();
      trunkMat.dispose();
      foliageGeos.forEach((g) => g.dispose());
      leafMats.forEach((m) => m.dispose());
      pGeo.dispose();
      pMat.dispose();
      particleTex.dispose();
      renderer.dispose();
      if (renderer.domElement.parentNode === container) {
        container.removeChild(renderer.domElement);
      }
    };
  }, [isDark]);

  return <div ref={mountRef} className="absolute inset-0 w-full h-full pointer-events-none" />;
});
