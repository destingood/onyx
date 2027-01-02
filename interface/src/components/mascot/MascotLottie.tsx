import { LottieLight } from "lottie-react";

/** Chargé à la demande : le moteur Lottie ne pèse rien tant qu'aucune animation n'est fournie. */
export default function MascotLottie({ data }: { data: object }) {
  return <LottieLight src={data} loop autoplay className="size-full" />;
}
