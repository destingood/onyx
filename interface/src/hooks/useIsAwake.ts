import { type RefObject, useContext, useEffect, useState } from "react";
import { AppContext } from "./appContext";

/**
 * Vrai quand l'élément mérite d'être animé : fenêtre visible et au premier plan, élément à l'écran, Mode jeu éteint.
 * Sert à mettre en pause vidéos, Lottie et boucles pendant que le joueur est en partie.
 */
export function useIsAwake(ref: RefObject<Element | null>): boolean {
  const [windowAwake, setWindowAwake] = useState(() => !document.hidden && document.hasFocus());
  const gameMode = useContext(AppContext)?.gameMode ?? false;
  const [onScreen, setOnScreen] = useState(false);

  useEffect(() => {
    const sync = () => setWindowAwake(!document.hidden && document.hasFocus());
    document.addEventListener("visibilitychange", sync);
    window.addEventListener("focus", sync);
    window.addEventListener("blur", sync);
    return () => {
      document.removeEventListener("visibilitychange", sync);
      window.removeEventListener("focus", sync);
      window.removeEventListener("blur", sync);
    };
  }, []);

  useEffect(() => {
    const element = ref.current;
    if (!element) return;
    const observer = new IntersectionObserver((entries) => setOnScreen(entries.some((e) => e.isIntersecting)), {
      threshold: 0.1,
    });
    observer.observe(element);
    return () => observer.disconnect();
  }, [ref]);

  return windowAwake && onScreen && !gameMode;
}
