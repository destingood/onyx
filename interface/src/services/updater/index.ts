import { inOnyx } from "@/lib/host";
import type { UpdateAdapter } from "./contract";

/**
 * ONYX : la couche C#. Navigateur de développement : le simulateur. Navigateur ordinaire (démonstration livrée) : rien, aucune mise à jour
 * n'y est inventée. Une autre coque passe son HttpManifestAdapter à useUpdateStore.getState().connect().
 */
export async function chooseAdapter(): Promise<UpdateAdapter | null> {
  if (inOnyx) return (await import("./hostAdapter")).hostAdapter;
  if (__DEV_SIMULATOR__) return (await import("./simulator")).simulatorAdapter;
  return null;
}
