import { ask, onHost } from "@/lib/host";
import { type ReleaseNotes, type UpdateAdapter, type UpdateSnapshot, releaseSchema, snapshotSchema } from "./contract";

/** Dans la fenêtre d'ONYX : tout se passe en C# (src/MajEtatMachine.cs). La page demande et affiche la réponse. */
export const hostAdapter: UpdateAdapter = {
  snapshot: async () => snapshotSchema.parse(await ask("maj-etat")),
  listen: (onChange) =>
    onHost((evt, data) => {
      if (evt !== "maj-etat") return;
      const lu = snapshotSchema.safeParse(data);
      if (lu.success) onChange(lu.data);
      else console.error("maj-etat illisible", lu.error.issues);
    }),
  check: () => ask("maj-geste", { nom: "verifier" }),
  download: () => ask("maj-geste", { nom: "telecharger" }),
  pause: () => ask("maj-geste", { nom: "pause" }),
  cancel: () => ask("maj-geste", { nom: "annuler" }),
  install: () => ask("maj-geste", { nom: "installer" }),
  rollback: () => ask("maj-geste", { nom: "revenir" }),
  skip: () => ask("maj-geste", { nom: "ignorer" }),
  notesSeen: () => ask("maj-geste", { nom: "notes-vues" }),
  option: async (nom, on): Promise<UpdateSnapshot> => snapshotSchema.parse(await ask("maj-option", { nom, on })),
  history: async (): Promise<ReleaseNotes[]> => releaseSchema.array().parse(await ask("maj-notes")),
};
