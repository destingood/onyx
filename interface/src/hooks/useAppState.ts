import { useContext } from "react";
import { AppContext, type AppState } from "./appContext";

export function useAppState(): AppState {
  const value = useContext(AppContext);
  if (!value) throw new Error("useAppState doit être appelé sous un fournisseur");
  return value;
}
