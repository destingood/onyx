import { createContext, type ReactNode, useContext, useEffect, useState } from "react";
import type { TelemetryKey } from "@/data/types";
import { ask } from "@/lib/host";

/** Valeur absente ou null : ce PC ne la donne pas, l'écran affiche « — ». */
export type TelemetrySample = Partial<Record<TelemetryKey, number | null>>;

export interface TelemetrySource {
  simulated: boolean;
  read(): TelemetrySample | Promise<TelemetrySample>;
}

export interface Telemetry {
  simulated: boolean;
  /** Dernier relevé, ou null tant que rien n'a été lu. */
  current: TelemetrySample | null;
  history: TelemetrySample[];
}

const INTERVAL_MS = 1500;
const CAPACITY = 32;

const hostSource: TelemetrySource = {
  simulated: false,
  read: async () => (await ask<TelemetrySample | null>("mesure")) ?? {},
};

type Simulated = Record<"cpu" | "gpu" | "ram" | "ping", number>;

/** Marche aléatoire ramenée vers une valeur de repos : des courbes plausibles, sans saut brusque. */
function createSimulatedSource(): TelemetrySource {
  const rest: Simulated = { cpu: 34, gpu: 62, ram: 47, ping: 18 };
  const spread: Simulated = { cpu: 9, gpu: 8, ram: 1.2, ping: 3 };
  const limit: Simulated = { cpu: 100, gpu: 100, ram: 100, ping: 60 };
  const value = { ...rest };
  const speed: Simulated = { cpu: 0, gpu: 0, ram: 0, ping: 0 };
  return {
    simulated: true,
    read() {
      for (const key of Object.keys(value) as (keyof Simulated)[]) {
        speed[key] = speed[key] * 0.55 + (rest[key] - value[key]) * 0.14 + (Math.random() - 0.5) * spread[key];
        value[key] = Math.min(limit[key], Math.max(1, value[key] + speed[key]));
      }
      return { ...value };
    },
  };
}

function useLiveTelemetry(source: TelemetrySource, paused: boolean): Telemetry {
  const [history, setHistory] = useState<TelemetrySample[]>([]);

  useEffect(() => {
    if (paused) return;
    let alive = true;
    let busy = false;
    const push = async () => {
      // Fenêtre masquée ou lecture encore en cours : on saute ce tour au lieu d'empiler les demandes.
      if (busy || document.hidden) return;
      busy = true;
      try {
        const sample = await source.read();
        if (alive) setHistory((h) => [...h.slice(1 - CAPACITY), sample]);
      } catch (error) {
        console.warn("Relevé du matériel impossible", error);
      } finally {
        busy = false;
      }
    };
    void push();
    const timer = window.setInterval(() => void push(), INTERVAL_MS);
    return () => {
      alive = false;
      window.clearInterval(timer);
    };
  }, [source, paused]);

  return { simulated: source.simulated, current: history.at(-1) ?? null, history };
}

const TelemetryContext = createContext<Telemetry | null>(null);

/** Un seul relevé pour toute l'application : changer de page ne remet pas les courbes à zéro. */
export function TelemetryProvider({ host, paused, children }: { host: boolean; paused: boolean; children: ReactNode }) {
  const [source] = useState(() => (host ? hostSource : createSimulatedSource()));
  const telemetry = useLiveTelemetry(source, paused);
  return <TelemetryContext.Provider value={telemetry}>{children}</TelemetryContext.Provider>;
}

export function useTelemetry(): Telemetry {
  const value = useContext(TelemetryContext);
  if (!value) throw new Error("useTelemetry doit être appelé sous TelemetryProvider");
  return value;
}
