import { useGLTF } from "@react-three/drei";
import { Canvas, useFrame } from "@react-three/fiber";
import { Suspense, useRef } from "react";
import type { Group } from "three";

function Modele({ url }: { url: string }) {
  const groupe = useRef<Group>(null);
  // Ni Draco ni Meshopt : leurs décodeurs sont en WebAssembly, que la page interdit. Exporter le .glb sans compression.
  const { scene } = useGLTF(url, false, false);
  useFrame(({ clock, pointer }) => {
    if (!groupe.current) return;
    groupe.current.position.y = Math.sin(clock.elapsedTime * 1.7) * 0.05;
    groupe.current.rotation.y = pointer.x * 0.5;
  });
  return <primitive ref={groupe} object={scene} />;
}

/** Modèle 3D de NIX, chargé seulement si `mascot.glbUrl` est rempli. */
export default function NixGlb({ url, awake }: { url: string; awake: boolean }) {
  return (
    <Canvas frameloop={awake ? "always" : "demand"} dpr={[1, 1.5]} camera={{ position: [0, 0, 3], fov: 40 }} gl={{ alpha: true, powerPreference: "low-power" }}>
      <ambientLight intensity={0.6} />
      <directionalLight position={[2, 3, 4]} intensity={2.2} color="#f2cf85" />
      <directionalLight position={[-3, 1, -2]} intensity={1.4} />
      <Suspense fallback={null}>
        <Modele url={url} />
      </Suspense>
    </Canvas>
  );
}
