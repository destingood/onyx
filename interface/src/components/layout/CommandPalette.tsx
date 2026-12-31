import { Command } from "cmdk";
import { Bot, Gamepad2, Gauge, Languages, type LucideIcon, Play, Power, Rocket, Search, Sparkles, SquareTerminal, Undo2, Wand2, Wrench } from "lucide-react";
import { useEffect, useState } from "react";
import { Dialog } from "@/components/ui/Dialog";
import { allNavItems, extraPages } from "@/config/navigation";
import { ui } from "@/data/mockData";
import type { AppCommand } from "@/data/types";
import { useAppState } from "@/hooks/useAppState";
import { t } from "@/lib/langue";

interface PaletteAction {
  label: string;
  /** Mots reconnus en plus du nom, dans les deux langues. */
  keywords: string[];
  icon: LucideIcon;
  command: AppCommand;
}

const common: PaletteAction[] = [
  { label: t("Appliquer le prochain conseil"), keywords: ["plan", "action", "optimiser", "next"], icon: Wand2, command: { type: "applyNext" } },
  { label: t("Tout rétablir"), keywords: ["annuler", "défaire", "undo", "revert"], icon: Undo2, command: { type: "revertAll" } },
  { label: t("Activer ou couper le mode jeu"), keywords: ["gaming"], icon: Gamepad2, command: { type: "toggleGameMode" } },
  { label: t("Relancer le dernier jeu"), keywords: ["jouer", "reprendre", "play"], icon: Play, command: { type: "play" } },
  { label: t("Ouvrir l'assistant"), keywords: ["aide", "question", "help"], icon: Bot, command: { type: "openAssistant" } },
];
const demoOnly: PaletteAction[] = [
  { label: "Mettre ONYX en veille ou l'activer", keywords: ["pause", "arrêter"], icon: Power, command: { type: "toggleActive" } },
];
const hostOnly: PaletteAction[] = [
  { label: t("Optimiser mon PC"), keywords: ["tout", "réglages", "boost"], icon: Rocket, command: { type: "host", cmd: "action", nom: "tout-optimiser" } },
  { label: t("Mesurer avant et après"), keywords: ["preuve", "fps", "benchmark"], icon: Gauge, command: { type: "host", cmd: "action", nom: "prouver" } },
  { label: t("Annuler le dernier lot"), keywords: ["undo", "revert"], icon: Undo2, command: { type: "host", cmd: "action", nom: "dernier-lot" } },
  { label: t("Changer de langue"), keywords: ["english", "français", "language"], icon: Languages, command: { type: "host", cmd: "action", nom: "langue" } },
  { label: t("Afficher la console"), keywords: ["journal", "log", "F11"], icon: SquareTerminal, command: { type: "host", cmd: "action", nom: "console" } },
];
const proAction: PaletteAction = {
  label: t("Voir ONYX Pro"),
  keywords: ["débloquer", "offre", "prix"],
  icon: Sparkles,
  command: { type: "openPro" },
};

const itemClass =
  "flex h-10 items-center gap-3 rounded-lg px-3 text-sm text-doux data-[selected=true]:bg-accent/12 data-[selected=true]:text-accent";
const groupClass =
  "[&_[cmdk-group-heading]]:px-3 [&_[cmdk-group-heading]]:pt-3 [&_[cmdk-group-heading]]:pb-1.5 [&_[cmdk-group-heading]]:text-xs [&_[cmdk-group-heading]]:font-semibold [&_[cmdk-group-heading]]:text-discret";

function Results({ choose }: { choose: (command: AppCommand) => void }) {
  const { demo, proOffered, tools } = useAppState();
  const [search, setSearch] = useState("");
  const actions = [...common, ...(demo ? demoOnly : hostOnly), ...(proOffered ? [proAction] : [])];
  const pages = demo ? allNavItems : [...allNavItems, ...extraPages];
  return (
    <Command label={ui.search} loop>
      <div className="flex items-center gap-3 border-b border-texte/[0.07] px-4">
        <Search className="size-4 text-accent" aria-hidden="true" />
        <Command.Input
          autoFocus
          value={search}
          onValueChange={setSearch}
          placeholder={demo ? "Une page, une action…" : t("Une page, un outil, une action…")}
          className="h-13 flex-1 bg-transparent text-[0.9375rem] outline-none placeholder:text-discret"
        />
        <kbd className="rounded-md bg-tuile px-1.5 py-0.5 font-mono text-[0.6875rem] text-doux">{t("Échap")}</kbd>
      </div>
      <Command.List className="max-h-[52vh] overflow-y-auto p-2">
        <Command.Empty className="px-3 py-8 text-center text-sm text-doux">{t("Rien ne correspond. Essaie un autre mot.")}</Command.Empty>
        <Command.Group heading={t("Actions")} className={groupClass}>
          {actions.map(({ label, keywords, icon: Icon, command }) => (
            <Command.Item key={label} value={label} keywords={keywords} onSelect={() => choose(command)} className={itemClass}>
              <Icon className="size-4" aria-hidden="true" />
              {label}
            </Command.Item>
          ))}
        </Command.Group>
        <Command.Group heading={t("Aller à")} className={groupClass}>
          {pages.map(({ id, label, icon: Icon }) => (
            <Command.Item key={id} value={`page ${label}`} onSelect={() => choose({ type: "view", view: id })} className={itemClass}>
              <Icon className="size-4" aria-hidden="true" />
              {label}
            </Command.Item>
          ))}
        </Command.Group>
        {/* La liste complète des outils ne s'affiche qu'à la première lettre : avant, elle noierait le reste. */}
        {search && tools.length > 0 && (
          <Command.Group heading={t("Outils")} className={groupClass}>
            {tools.map(({ id, nom, aide, mots, bascule }) => (
              <Command.Item
                key={id}
                value={`${nom} ${id}`}
                keywords={[mots]}
                onSelect={() => choose(bascule ? { type: "view", view: "outils" } : { type: "host", cmd: "outil", nom: id })}
                className={itemClass}
              >
                <Wrench className="size-4 shrink-0" aria-hidden="true" />
                <span className="shrink-0">{nom}</span>
                <span className="truncate text-xs text-discret">{aide}</span>
              </Command.Item>
            ))}
          </Command.Group>
        )}
      </Command.List>
    </Command>
  );
}

export function CommandPalette() {
  const { paletteOpen, setPaletteOpen, run } = useAppState();

  useEffect(() => {
    const onKey = (e: KeyboardEvent) => {
      if ((e.ctrlKey || e.metaKey) && e.key.toLowerCase() === "k") {
        e.preventDefault();
        setPaletteOpen(!paletteOpen);
      }
    };
    window.addEventListener("keydown", onKey);
    return () => window.removeEventListener("keydown", onKey);
  }, [paletteOpen, setPaletteOpen]);

  const choose = (command: AppCommand) => {
    setPaletteOpen(false);
    run(command);
  };

  return (
    <Dialog open={paletteOpen} onClose={() => setPaletteOpen(false)} label={ui.search} className="mt-[14vh] w-[560px]">
      <Results choose={choose} />
    </Dialog>
  );
}
