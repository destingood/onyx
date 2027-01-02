import Markdown, { type Components } from "react-markdown";
import remarkGfm from "remark-gfm";
import { hote } from "@/copilot/core/host";

/** Le texte d'une IA est une donnée : ni HTML, ni image, et un lien s'ouvre par ONYX, qui vérifie l'adresse. */
const composants: Components = {
  a: ({ href, children }) =>
    href?.startsWith("https://") ? (
      <button type="button" title={href} onClick={() => void hote.lien(href).catch(() => undefined)} className="text-accent underline underline-offset-4 hover:text-accent-vif">
        {children}
      </button>
    ) : (
      <span>{children}</span>
    ),
  img: ({ alt }) => (alt ? <span className="text-discret">{alt}</span> : null),
  p: ({ children }) => <p className="leading-relaxed">{children}</p>,
  ul: ({ children }) => <ul className="list-disc space-y-1 pl-5 marker:text-accent">{children}</ul>,
  ol: ({ children }) => <ol className="list-decimal space-y-1 pl-5 marker:text-accent">{children}</ol>,
  code: ({ children }) => <code className="rounded bg-fond/60 px-1.5 py-0.5 font-mono text-[0.8125em]">{children}</code>,
  pre: ({ children }) => <pre className="overflow-x-auto rounded-lg bg-fond/60 p-3 text-xs [&_code]:bg-transparent [&_code]:p-0">{children}</pre>,
  table: ({ children }) => (
    <div className="overflow-x-auto">
      <table className="w-full text-left text-xs [&_td]:border-t [&_td]:border-texte/[0.07] [&_td]:py-1.5 [&_td]:pr-3 [&_th]:py-1.5 [&_th]:pr-3">{children}</table>
    </div>
  ),
};
// Un titre dans une bulle de discussion n'a pas à s'imposer à la page : même taille que le texte.
for (const h of ["h1", "h2", "h3", "h4", "h5", "h6"] as const) composants[h] = ({ children }) => <p className="font-semibold">{children}</p>;

export function Reponse({ texte }: { texte: string }) {
  return (
    <div className="space-y-2 text-sm break-words select-text">
      <Markdown remarkPlugins={[remarkGfm]} components={composants}>
        {texte}
      </Markdown>
    </div>
  );
}
