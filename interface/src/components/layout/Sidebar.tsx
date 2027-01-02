import { motion } from "framer-motion";
import { ArrowRight, type LucideIcon, PanelLeftClose, PanelLeftOpen, Search, UserRound } from "lucide-react";
import { useEffect, useRef } from "react";
import { OnyxMascotLogo, OnyxWordmark } from "@/components/brand/OnyxMascotLogo";
import { navFooter, navGroups, parentView } from "@/config/navigation";
import { app, ui, user } from "@/data/mockData";
import { useAppState } from "@/hooks/useAppState";
import { cn } from "@/lib/cn";

interface NavButtonProps {
  label: string;
  icon: LucideIcon;
  current: boolean;
  collapsed: boolean;
  onClick: () => void;
}

function NavButton({ label, icon: Icon, current, collapsed, onClick }: NavButtonProps) {
  const button = useRef<HTMLButtonElement>(null);
  // Fenêtre basse : la page ouverte depuis un bouton ou Ctrl K reste visible dans le menu.
  useEffect(() => {
    if (current) button.current?.scrollIntoView({ block: "nearest" });
  }, [current]);
  return (
    <button
      ref={button}
      type="button"
      onClick={onClick}
      aria-current={current ? "page" : undefined}
      aria-label={label}
      title={collapsed ? label : undefined}
      className={cn(
        "relative flex h-9 w-full items-center gap-3 rounded-lg text-[0.8125rem] font-medium transition-colors duration-150",
        collapsed ? "justify-center" : "px-3",
        current ? "text-accent" : "text-doux hover:bg-tuile/60 hover:text-texte",
      )}
    >
      {current && (
        <motion.span
          layoutId="onglet-actif"
          aria-hidden="true"
          transition={{ type: "spring", stiffness: 480, damping: 38 }}
          className="absolute inset-0 rounded-lg border border-accent/35 bg-accent/12"
        />
      )}
      <Icon className="relative size-[1.125rem] shrink-0" aria-hidden="true" />
      {!collapsed && <span className="relative truncate">{label}</span>}
    </button>
  );
}

export function Sidebar() {
  const { demo, view, isPro, proOffered, planName, run, setPaletteOpen, collapsed, collapseForced, setCollapsed } = useAppState();
  const current = parentView[view] ?? view;
  const name = demo ? user.pseudo : ui.account;
  const Toggle = collapsed ? PanelLeftOpen : PanelLeftClose;
  const toggleLabel = collapsed ? ui.expand : ui.collapse;

  return (
    <aside
      className={cn("relative z-10 flex h-full shrink-0 flex-col border-r border-trait/70 bg-rail", collapsed ? "w-[72px] px-3" : "w-[248px] px-3.5")}
    >
      <div className={cn("flex shrink-0 items-center py-4", collapsed ? "flex-col gap-3" : "gap-3 px-1")}>
        <span className="grid size-10 shrink-0 place-items-center rounded-full border border-accent/35 bg-fond">
          <OnyxMascotLogo variant="mark" petit className="size-6" />
        </span>
        {!collapsed && (
          <div className="min-w-0 flex-1">
            <OnyxWordmark className="h-3.5" />
            <p className="mt-1.5 text-[0.6875rem] text-discret">{app.tagline}</p>
          </div>
        )}
        {!collapseForced && <button
          type="button"
          onClick={() => setCollapsed(!collapsed)}
          aria-label={toggleLabel}
          title={toggleLabel}
          className="grid size-8 shrink-0 place-items-center rounded-lg text-discret transition-colors hover:bg-tuile hover:text-texte"
        >
          <Toggle className="size-[1.125rem]" aria-hidden="true" />
        </button>}
      </div>

      <button
        type="button"
        onClick={() => setPaletteOpen(true)}
        aria-label={`${ui.search} (${ui.shortcut})`}
        className={cn(
          "flex h-10 shrink-0 items-center gap-2.5 rounded-lg border border-texte/[0.07] bg-carte text-[0.8125rem] text-discret transition-colors hover:border-accent/35 hover:text-doux",
          collapsed ? "justify-center" : "px-3",
        )}
      >
        <Search className="size-4 shrink-0" aria-hidden="true" />
        {!collapsed && (
          <>
            <span className="flex-1 text-left">{ui.search}</span>
            <kbd className="rounded-md bg-tuile px-1.5 py-0.5 font-mono text-[0.6875rem] text-doux">{ui.shortcut}</kbd>
          </>
        )}
      </button>

      <nav aria-label={ui.mainNav} className="-mx-1 mt-3 min-h-0 flex-1 overflow-y-auto px-1 pb-3">
        {navGroups.map((group) => (
          <div key={group.title || "accueil"} className="mb-1.5">
            {group.title &&
              (collapsed ? (
                <hr className="mx-3 my-2.5 border-trait" />
              ) : (
                <h2 className="px-3 pt-2.5 pb-1.5 text-[0.6875rem] font-semibold tracking-[0.12em] text-discret uppercase">{group.title}</h2>
              ))}
            {group.items.map((item) => (
              <NavButton
                key={item.id}
                {...item}
                current={current === item.id}
                collapsed={collapsed}
                onClick={() => run({ type: "view", view: item.id })}
              />
            ))}
          </div>
        ))}
      </nav>

      <div className="shrink-0 border-t border-trait/70 pt-2.5 pb-3">
        {navFooter.map((item) => (
          <NavButton
            key={item.id}
            {...item}
            current={current === item.id}
            collapsed={collapsed}
            onClick={() => run({ type: "view", view: item.id })}
          />
        ))}
        {(demo || proOffered) && <button
          type="button"
          onClick={() => run({ type: "openPro" })}
          aria-label={isPro ? ui.unlocked : ui.unlock}
          title={collapsed ? ui.unlock : undefined}
          className={cn(
            "group mt-2.5 flex h-10 w-full items-center rounded-full border border-accent/60 bg-accent/12 font-display text-[0.6875rem] font-bold text-accent uppercase transition-colors hover:bg-accent/20",
            collapsed ? "justify-center" : "justify-between px-4",
          )}
        >
          {!collapsed && <span>{isPro ? ui.unlocked : ui.unlock}</span>}
          <ArrowRight className="size-4 transition-transform group-hover:translate-x-0.5" aria-hidden="true" />
        </button>}
        <button
          type="button"
          onClick={() => run({ type: "view", view: "compte" })}
          aria-label={demo ? `${ui.account}, ${name}` : name}
          aria-current={view === "compte" ? "page" : undefined}
          className={cn(
            "mt-2.5 flex w-full items-center gap-3 rounded-xl py-1.5 text-left transition-colors hover:bg-tuile/60",
            collapsed ? "justify-center" : "px-2",
          )}
        >
          <span className="grid size-9 shrink-0 place-items-center rounded-full bg-accent font-display text-sm font-bold text-encre">
            {demo ? user.initials : <UserRound className="size-[1.125rem]" aria-hidden="true" />}
          </span>
          {!collapsed && (
            <span className="min-w-0">
              <span className="block truncate text-[0.8125rem] font-semibold">{name}</span>
              <span className="block truncate text-xs text-discret">{planName}</span>
            </span>
          )}
        </button>
      </div>
    </aside>
  );
}
