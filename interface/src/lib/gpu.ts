/** Ce que le PC sait dessiner. « logiciel » : le processeur ferait le travail de la carte graphique, l'arène reste en 2D. */
export type Rendu3D = "ok" | "logiciel" | "absent";

let connu: Rendu3D | undefined;

export function rendu3D(): Rendu3D {
  if (connu) return connu;
  const toile = document.createElement("canvas");
  const gl = toile.getContext("webgl2", { failIfMajorPerformanceCaveat: true }) ?? toile.getContext("webgl2");
  if (!gl) return (connu = "absent");
  const info = gl.getExtension("WEBGL_debug_renderer_info");
  const nom = String(gl.getParameter(info ? info.UNMASKED_RENDERER_WEBGL : gl.RENDERER));
  gl.getExtension("WEBGL_lose_context")?.loseContext();
  return (connu = /swiftshader|llvmpipe|softpipe|basic render|software/i.test(nom) ? "logiciel" : "ok");
}
