import { useCallback, useEffect, useRef, useState } from "react";
import type { Notice } from "./appContext";

export function useNotice() {
  const [notice, setNotice] = useState<Notice | null>(null);
  const lastId = useRef(0);
  const notify = useCallback((text: string) => setNotice({ id: ++lastId.current, text }), []);

  useEffect(() => {
    if (!notice) return;
    const timer = window.setTimeout(() => setNotice(null), 4000);
    return () => window.clearTimeout(timer);
  }, [notice]);

  return { notice, notify };
}
