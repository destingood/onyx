import { MeshReflectorMaterial } from "@react-three/drei";
import { Canvas, useFrame, useThree } from "@react-three/fiber";
import { Bloom, EffectComposer, ToneMapping } from "@react-three/postprocessing";
import { ToneMappingMode } from "postprocessing";
import { type RefObject, useEffect, useLayoutEffect, useMemo, useRef } from "react";
import { type Group, type InstancedMesh, MathUtils, type Mesh, Object3D, type PerspectiveCamera, Raycaster, Shape, Vector2, Vector3 } from "three";
import nix from "@/components/brand/nix.json";
import { type Cible, trajectoire } from "@/hooks/useEchauffement";
import { FiltreEffet } from "./filtreEffet";
import type { Ambiance, Mesure, Qualite, SceneProps } from "./types";

const FOV = 46;
const CAMERA = new Vector3(0, 1.5, 5);
const REGARD = new Vector3(0, 1.12, 0);
/** Plan des cibles : devant les mannequins, pour qu'aucune ne soit cachée. */
const PLAN_Z = 1.9;
const DEMI_H = Math.tan((FOV * Math.PI) / 360) * (CAMERA.z - PLAN_Z);
/** Hauteur visée par le centre de l'écran, une fois arrivée au plan des cibles. */
const HAUTEUR = CAMERA.y + ((REGARD.y - CAMERA.y) * (CAMERA.z - PLAN_Z)) / CAMERA.z;
/** Après une pause, la première image ne doit pas faire sauter la scène. */
const PAS_MAX = 0.05;

const poseCible = (v: Vector3, x: number, y: number, aspect: number) => v.set(x * DEMI_H * aspect, HAUTEUR + y * DEMI_H, PLAN_Z);

interface Scene3DProps extends SceneProps {
  qualite: Qualite;
  onMesure: (m: Mesure) => void;
  onPerdu: () => void;
}

/* ---------- Décor ---------- */

/** La tête de NIX : la coque percée par la visière, les deux yeux posés dedans. */
function useMarque() {
  return useMemo(() => {
    const forme = (points: string) => new Shape(points.split(" ").map((c) => c.split(",").map(Number)).map(([x = 0, y = 0]) => new Vector2((x - 32) / 32, (32 - y) / 32)));
    const coque = forme(nix.grand.coque);
    coque.holes.push(forme(nix.grand.visiere));
    return [coque, forme(nix.grand.oeilG), forme(nix.grand.oeilD)];
  }, []);
}

function Neon({ position, taille, couleur, force = 2.2 }: { position: [number, number, number]; taille: [number, number, number]; couleur: string; force?: number }) {
  return (
    <mesh position={position}>
      <boxGeometry args={taille} />
      <meshStandardMaterial color="#000" emissive={couleur} emissiveIntensity={force} />
    </mesh>
  );
}

function Decor({ haute, neon }: { haute: boolean; neon: string }) {
  const marque = useMarque();
  return (
    <>
      <mesh rotation-x={-Math.PI / 2} position={[0, 0, -0.5]} receiveShadow>
        <planeGeometry args={[30, 16]} />
        {haute ? (
          <MeshReflectorMaterial color="#2a2824" metalness={0.6} roughness={0.75} mirror={0.55} resolution={512} blur={[260, 70]} mixBlur={1} mixStrength={6} depthScale={0.6} minDepthThreshold={0.4} maxDepthThreshold={1.3} />
        ) : (
          <meshStandardMaterial color="#201f1b" metalness={0.55} roughness={0.5} />
        )}
      </mesh>
      {/* Mur du fond : panneaux séparés par des joints lumineux */}
      {[-3, -2, -1, 0, 1, 2, 3].map((i) => (
        <mesh key={i} position={[i * 2.5, 3, -5 - Math.abs(i) * 0.06]} receiveShadow>
          <boxGeometry args={[2.34, 6, 0.3]} />
          <meshStandardMaterial color={i % 2 ? "#26241f" : "#2e2c26"} metalness={0.45} roughness={0.55} />
        </mesh>
      ))}
      {[-2.5, -1.5, 1.5, 2.5].map((i) => (
        <Neon key={i} position={[i * 2.5, 2.7, -4.95]} taille={[0.035, 4.9, 0.04]} couleur={neon} />
      ))}
      <Neon position={[0, 0.06, -4.78]} taille={[17, 0.03, 0.03]} couleur={neon} force={1.4} />
      <mesh position={[0, 2.25, -4.83]} scale={1.1}>
        <shapeGeometry args={[marque]} />
        <meshStandardMaterial color="#3a301c" emissive={neon} emissiveIntensity={0.5} metalness={0.8} roughness={0.35} />
      </mesh>
      {/* Piliers de côté, chanfreinés */}
      {[-1, 1].flatMap((cote) =>
        [-3, -0.4].map((z) => (
          <group key={`${cote}${z}`} position={[cote * 5.6, 3, z]} rotation-y={Math.PI / 8}>
            <mesh castShadow receiveShadow>
              <cylinderGeometry args={[0.5, 0.58, 6, 8]} />
              <meshStandardMaterial color="#24221d" metalness={0.6} roughness={0.45} flatShading />
            </mesh>
            <Neon position={[cote * -0.44, 0, 0.3]} taille={[0.03, 3, 0.03]} couleur={neon} force={1.6} />
          </group>
        )),
      )}
      {/* Caisses basses */}
      {([[-4.2, -2.6, 0.62], [3.9, -2.9, 0.75], [4.9, -2, 0.45]] as const).map(([x, z, h]) => (
        <mesh key={x} position={[x, h / 2, z]} rotation-y={x * 0.2} castShadow receiveShadow>
          <boxGeometry args={[h * 1.5, h, h]} />
          <meshStandardMaterial color="#33302a" metalness={0.5} roughness={0.5} />
        </mesh>
      ))}
    </>
  );
}

/* ---------- Mannequins ---------- */

const COQUE = { color: "#6e6a5e", metalness: 0.5, roughness: 0.42, flatShading: true } as const;
const JOINT = { color: "#26241f", metalness: 0.3, roughness: 0.7 } as const;

function Segment({ longueur, rayon }: { longueur: number; rayon: number }) {
  return (
    <>
      <mesh castShadow>
        <sphereGeometry args={[rayon * 0.95, 10, 8]} />
        <meshStandardMaterial {...JOINT} />
      </mesh>
      <mesh position-y={-longueur / 2} castShadow>
        <cylinderGeometry args={[rayon * 1.1, rayon * 0.8, longueur * 0.84, 6]} />
        <meshStandardMaterial {...COQUE} />
      </mesh>
    </>
  );
}

interface MannequinProps {
  x: number;
  z: number;
  phase: number;
  strafe: boolean;
  calme: boolean;
  neon: string;
  onPas: (pan: number, force: number) => void;
}

/** Mannequin articulé : il respire, et marche de côté quand le strafe est allumé. Chaque appui émet un pas. */
function Mannequin({ x, z, phase, strafe, calme, neon, onPas }: MannequinProps) {
  const corps = useRef<Group>(null);
  const buste = useRef<Group>(null);
  const membres = useRef<Record<"hg" | "hd" | "gg" | "gd" | "eg" | "ed", Group | null>>({ hg: null, hd: null, gg: null, gd: null, eg: null, ed: null });
  const etat = useRef({ t: phase, elan: 0, cadence: 0, appui: 0 });
  const prend = (k: keyof typeof membres.current) => (g: Group | null) => void (membres.current[k] = g);

  useFrame((_, brut) => {
    if (calme || !corps.current || !buste.current) return;
    const dt = Math.min(brut, PAS_MAX);
    const e = etat.current;
    const m = membres.current;
    e.t += dt;
    e.elan = MathUtils.damp(e.elan, strafe ? 1 : 0, 4, dt);
    // Deux sinus : les demi-tours ne tombent pas à intervalle fixe, comme un vrai joueur.
    const position = Math.sin(e.t * 1.15) * 0.75 + Math.sin(e.t * 2.7 + phase) * 0.22;
    const vitesse = (Math.cos(e.t * 1.15) * 0.86 + Math.cos(e.t * 2.7 + phase) * 0.6) * e.elan;
    corps.current.position.x = x + position * e.elan;
    corps.current.rotation.z = -vitesse * 0.05;
    e.cadence += Math.abs(vitesse) * dt * 7.5;
    const pas = Math.sin(e.cadence);
    const ampleur = Math.min(1, Math.abs(vitesse)) * 0.55;
    const souffle = Math.sin(e.t * 1.9) * 0.012;
    buste.current.scale.set(1 + souffle, 1 + souffle * 0.6, 1 + souffle * 1.6);
    corps.current.position.y = Math.abs(Math.cos(e.cadence)) * ampleur * 0.05 - ampleur * 0.03;
    if (m.hg) m.hg.rotation.set(pas * ampleur, 0, vitesse * 0.14);
    if (m.hd) m.hd.rotation.set(-pas * ampleur, 0, vitesse * 0.14);
    if (m.gg) m.gg.rotation.x = Math.max(0, -pas) * ampleur * 1.5 + 0.08;
    if (m.gd) m.gd.rotation.x = Math.max(0, pas) * ampleur * 1.5 + 0.08;
    if (m.eg) m.eg.rotation.x = -0.55 - pas * ampleur * 0.25 + souffle * 2;
    if (m.ed) m.ed.rotation.x = -0.55 + pas * ampleur * 0.25 + souffle * 2;
    const appui = Math.floor(e.cadence / Math.PI);
    if (appui !== e.appui) {
      e.appui = appui;
      if (ampleur > 0.12) onPas(MathUtils.clamp(corps.current.position.x / 2.6, -1, 1), Math.min(1, ampleur * 1.8));
    }
  });

  return (
    <group ref={corps} position={[x, 0, z]}>
      {[-1, 1].map((c) => (
        <group key={c} ref={prend(c < 0 ? "hg" : "hd")} position={[c * 0.115, 0.92, 0]} userData={{ zone: "corps" }}>
          <Segment longueur={0.44} rayon={0.095} />
          <group ref={prend(c < 0 ? "gg" : "gd")} position-y={-0.44} rotation-x={0.08}>
            <Segment longueur={0.42} rayon={0.075} />
            <mesh position={[0, -0.44, 0.05]} castShadow>
              <boxGeometry args={[0.12, 0.08, 0.26]} />
              <meshStandardMaterial {...JOINT} />
            </mesh>
          </group>
        </group>
      ))}
      <group ref={buste} position-y={0.94} userData={{ zone: "corps" }}>
        <mesh position-y={0.03} castShadow>
          <cylinderGeometry args={[0.17, 0.15, 0.17, 6]} />
          <meshStandardMaterial {...JOINT} />
        </mesh>
        <mesh position-y={0.34} scale={[1, 1, 0.62]} rotation-y={Math.PI / 6} castShadow>
          <cylinderGeometry args={[0.27, 0.17, 0.46, 6]} />
          <meshStandardMaterial {...COQUE} />
        </mesh>
        {[-1, 1].map((c) => (
          <mesh key={c} position={[c * 0.045, 0.37, 0.185]} rotation-z={c * -0.75}>
            <boxGeometry args={[0.13, 0.026, 0.02]} />
            <meshStandardMaterial color="#000" emissive={neon} emissiveIntensity={1.8} />
          </mesh>
        ))}
        {[-1, 1].map((c) => (
          <group key={c} ref={prend(c < 0 ? "eg" : "ed")} position={[c * 0.3, 0.5, 0]} rotation={[-0.55, 0, c * 0.14]}>
            <mesh castShadow>
              <icosahedronGeometry args={[0.105, 0]} />
              <meshStandardMaterial {...COQUE} />
            </mesh>
            <Segment longueur={0.29} rayon={0.062} />
            <group position-y={-0.29} rotation={[-1.05, 0, c * -0.5]}>
              <Segment longueur={0.27} rayon={0.05} />
            </group>
          </group>
        ))}
      </group>
      <group position-y={1.66} userData={{ zone: "tete" }}>
        <mesh position-y={-0.12}>
          <cylinderGeometry args={[0.05, 0.06, 0.12, 8]} />
          <meshStandardMaterial {...JOINT} />
        </mesh>
        <mesh scale={[0.92, 1.1, 1]} castShadow>
          <icosahedronGeometry args={[0.135, 1]} />
          <meshStandardMaterial {...COQUE} />
        </mesh>
        <mesh position={[0, 0.015, 0.11]}>
          <boxGeometry args={[0.17, 0.045, 0.05]} />
          <meshStandardMaterial color="#000" emissive={neon} emissiveIntensity={2.4} />
        </mesh>
      </group>
    </group>
  );
}

/* ---------- Cibles et éclats ---------- */

function CibleMesh({ cible, exercice, depuis, suis, calme, eveille }: { cible: Cible } & Pick<SceneProps, "exercice" | "depuis" | "suis" | "calme" | "eveille">) {
  const groupe = useRef<Group>(null);
  const anneau = useRef<Mesh>(null);
  const aspect = useThree((s) => s.size.width / s.size.height);
  const rayon = cible.r * 2 * DEMI_H;
  const suivi = exercice === "suivi";
  const age = useRef(0);

  useLayoutEffect(() => {
    if (groupe.current) poseCible(groupe.current.position, cible.x, cible.y, aspect);
  }, [cible, aspect]);

  useFrame(({ raycaster, pointer, camera }, brut) => {
    const g = groupe.current;
    if (!g) return;
    const dt = Math.min(brut, PAS_MAX);
    age.current += dt;
    g.scale.setScalar(calme ? 1 : Math.min(1, 0.4 + age.current * 7));
    if (anneau.current && !calme) anneau.current.rotation.z += dt * 1.6;
    if (!suivi || !eveille) return;
    const [x, y] = trajectoire(depuis());
    poseCible(g.position, x, y, aspect);
    raycaster.setFromCamera(pointer, camera);
    suis(raycaster.ray.distanceToPoint(g.position) < rayon, brut);
  });

  return (
    <group ref={groupe}>
      <mesh>
        <sphereGeometry args={[rayon, 24, 18]} />
        <meshStandardMaterial color="#c98a2b" emissive="#d98a1e" emissiveIntensity={0.55} metalness={0.2} roughness={0.3} />
      </mesh>
      <mesh ref={anneau}>
        <torusGeometry args={[rayon * 1.45, rayon * 0.07, 6, 32, Math.PI * 1.5]} />
        <meshStandardMaterial color="#000" emissive="#f2cf85" emissiveIntensity={1.8} />
      </mesh>
    </group>
  );
}

const ECLATS = 96;
const PAR_TIR = 16;
const VIE_S = 0.55;

interface Eclateur {
  lance: (p: Vector3) => void;
}

/** Réserve fixe de particules : un tir au but en réutilise seize, rien n'est créé en cours de route. */
function Eclats({ moteur }: { moteur: RefObject<Eclateur | null> }) {
  const mesh = useRef<InstancedMesh>(null);
  const invalide = useThree((s) => s.invalidate);
  const { pose, grains } = useMemo(() => ({ pose: new Object3D(), grains: Array.from({ length: ECLATS }, () => ({ p: new Vector3(), v: new Vector3(), vie: 0 })) }), []);
  const suivant = useRef(0);

  useLayoutEffect(() => {
    pose.scale.setScalar(0);
    pose.updateMatrix();
    for (let i = 0; i < ECLATS; i++) mesh.current?.setMatrixAt(i, pose.matrix);
    moteur.current = {
      lance: (p) => {
        for (let i = 0; i < PAR_TIR; i++) {
          const g = grains[suivant.current++ % ECLATS]!;
          g.p.copy(p);
          g.v.randomDirection().multiplyScalar(1.4 + Math.random() * 2);
          g.vie = VIE_S;
        }
        invalide();
      },
    };
    return () => {
      moteur.current = null;
    };
  }, [grains, invalide, moteur, pose]);

  useFrame((_, brut) => {
    const m = mesh.current;
    if (!m) return;
    const dt = Math.min(brut, PAS_MAX);
    let change = false;
    grains.forEach((g, i) => {
      if (g.vie <= 0) return;
      change = true;
      g.vie = Math.max(0, g.vie - dt);
      g.v.y -= 5 * dt;
      g.p.addScaledVector(g.v, dt);
      pose.position.copy(g.p);
      pose.rotation.set(g.vie * 9, i, 0);
      pose.scale.setScalar(g.vie / VIE_S);
      pose.updateMatrix();
      m.setMatrixAt(i, pose.matrix);
    });
    if (change) m.instanceMatrix.needsUpdate = true;
  });

  return (
    <instancedMesh ref={mesh} args={[undefined, undefined, ECLATS]} frustumCulled={false}>
      <tetrahedronGeometry args={[0.045, 0]} />
      <meshStandardMaterial color="#000" emissive="#f2cf85" emissiveIntensity={2.2} />
    </instancedMesh>
  );
}

/* ---------- Moteur ---------- */

function Regie({ calme, cibles, onTir, onMesure, onPerdu, moteur, mannequins }: Pick<Scene3DProps, "calme" | "cibles" | "onTir" | "onMesure" | "onPerdu"> & { moteur: RefObject<Eclateur | null>; mannequins: RefObject<Group | null> }) {
  const { gl, camera, size } = useThree();
  const images = useRef<number[]>([]);
  const fenetre = useRef({ n: 0, duree: 0 });
  const dernier = useRef({ cibles, onTir });
  dernier.current = { cibles, onTir };

  useFrame(({ pointer }, dt) => {
    const c = camera as PerspectiveCamera;
    if (!calme) {
      c.position.x = MathUtils.damp(c.position.x, MathUtils.clamp(pointer.x, -1, 1) * 0.32, 3, Math.min(dt, PAS_MAX));
      c.position.y = MathUtils.damp(c.position.y, CAMERA.y + MathUtils.clamp(pointer.y, -1, 1) * 0.12, 3, Math.min(dt, PAS_MAX));
    }
    c.lookAt(REGARD);
    // Une image séparée de plus d'une demi-seconde suit une pause : elle ne mesure rien.
    if (dt > 0.5) return;
    const l = images.current;
    l.push(dt);
    if (l.length > 400) l.shift();
    const f = fenetre.current;
    f.n++;
    f.duree += dt;
    if (f.duree < 0.5) return;
    const lentes = [...l].sort((a, b) => b - a).slice(0, Math.max(1, Math.round(l.length / 100)));
    onMesure({ fps: f.n / f.duree, ms: (1000 * f.duree) / f.n, low: lentes.length / lentes.reduce((a, b) => a + b, 0) });
    f.n = 0;
    f.duree = 0;
  });

  useEffect(() => {
    const toile = gl.domElement;
    const rayon = new Raycaster();
    const ou = new Vector2();
    const centre = new Vector3();
    const point = new Vector3();
    const tir = (e: PointerEvent) => {
      if (e.button !== 0) return;
      const r = toile.getBoundingClientRect();
      const px = e.clientX - r.left;
      const py = e.clientY - r.top;
      rayon.setFromCamera(ou.set((px / r.width) * 2 - 1, 1 - (py / r.height) * 2), camera);
      const vue = dernier.current;
      for (const c of vue.cibles) {
        poseCible(centre, c.x, c.y, r.width / r.height);
        if (rayon.ray.distanceToPoint(centre) > c.r * 2 * DEMI_H) continue;
        moteur.current?.lance(centre);
        vue.onTir({ px, py, id: c.id });
        return;
      }
      const touche = mannequins.current ? rayon.intersectObject(mannequins.current, true)[0] : undefined;
      let o = touche?.object ?? null;
      while (o && !o.userData.zone) o = o.parent;
      if (touche && o) moteur.current?.lance(point.copy(touche.point));
      vue.onTir({ px, py, zone: o?.userData.zone as "tete" | "corps" | undefined });
    };
    const perdu = (e: Event) => {
      e.preventDefault();
      onPerdu();
    };
    toile.addEventListener("pointerdown", tir);
    toile.addEventListener("webglcontextlost", perdu);
    return () => {
      toile.removeEventListener("pointerdown", tir);
      toile.removeEventListener("webglcontextlost", perdu);
    };
  }, [gl, camera, moteur, mannequins, onPerdu, size]);

  return null;
}

function Couleurs({ haute, courbe, apercu, partage }: { haute: boolean } & Pick<SceneProps, "courbe" | "apercu" | "partage">) {
  const effet = useMemo(() => new FiltreEffet(), []);
  const invalide = useThree((s) => s.invalidate);
  useEffect(() => () => effet.dispose(), [effet]);
  useLayoutEffect(() => {
    effet.regle(courbe, apercu, partage);
    invalide();
  }, [effet, courbe, apercu, partage, invalide]);
  return (
    <EffectComposer multisampling={haute ? 4 : 2}>
      {haute ? <Bloom mipmapBlur intensity={0.55} luminanceThreshold={1} luminanceSmoothing={0.2} radius={0.65} /> : null}
      <ToneMapping mode={ToneMappingMode.ACES_FILMIC} />
      <primitive object={effet} />
    </EffectComposer>
  );
}

function Lumieres({ ambiance, haute }: { ambiance: Ambiance; haute: boolean }) {
  return (
    <>
      <color attach="background" args={[ambiance.brume]} />
      <fog attach="fog" args={[ambiance.brume, 7, 17]} />
      <ambientLight intensity={0.75} color={ambiance.cle} />
      <directionalLight position={[-3.5, 5.5, 5]} intensity={3.4} color={ambiance.cle} castShadow={haute} shadow-mapSize={[1024, 1024]} shadow-camera-left={-6} shadow-camera-right={6} shadow-camera-top={6} shadow-camera-bottom={-2} shadow-bias={-0.0006} />
      <directionalLight position={[5, 2.5, 3]} intensity={0.9} color="#cfd3d6" />
      <directionalLight position={[1.5, 4, -6]} intensity={3.2} color={ambiance.contre} />
      <pointLight position={[0, 3.4, -3.4]} intensity={16} distance={9} color={ambiance.neon} />
    </>
  );
}

export default function Arene3D(props: Scene3DProps) {
  const { eveille, calme, strafe, ambiance, cibles, exercice, courbe, apercu, partage, depuis, suis, onTir, onPas, qualite, onMesure, onPerdu } = props;
  const haute = qualite === "haute";
  const moteur = useRef<Eclateur | null>(null);
  const mannequins = useRef<Group>(null);
  return (
    <Canvas
      // « demand » ne dessine que si un réglage change : endormie, l'arène ne coûte plus rien mais garde sa dernière image.
      frameloop={eveille ? "always" : "demand"}
      dpr={haute ? [1, 1.5] : 1}
      shadows={haute ? "percentage" : false}
      camera={{ fov: FOV, position: CAMERA.toArray(), near: 0.1, far: 40 }}
      gl={{ antialias: false, alpha: false, stencil: false, powerPreference: "high-performance" }}
    >
      <Lumieres ambiance={ambiance} haute={haute} />
      <Decor haute={haute} neon={ambiance.neon} />
      <group ref={mannequins}>
        <Mannequin x={-1.5} z={0.3} phase={0.4} strafe={strafe} calme={calme} neon={ambiance.neon} onPas={onPas} />
        <Mannequin x={1.75} z={-0.5} phase={2.6} strafe={strafe} calme={calme} neon={ambiance.neon} onPas={onPas} />
      </group>
      {cibles.map((c) => (
        <CibleMesh key={c.id} cible={c} exercice={exercice} depuis={depuis} suis={suis} calme={calme} eveille={eveille} />
      ))}
      <Eclats moteur={moteur} />
      <Regie calme={calme} cibles={cibles} onTir={onTir} onMesure={onMesure} onPerdu={onPerdu} moteur={moteur} mannequins={mannequins} />
      <Couleurs haute={haute} courbe={courbe} apercu={apercu} partage={partage} />
    </Canvas>
  );
}
