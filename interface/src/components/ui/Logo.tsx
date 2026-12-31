/** Le symbole d'ONYX, mêmes points que src/Logo.cs. */
export function Logo({ className }: { className?: string }) {
  return (
    <svg viewBox="0 0 100 100" className={className} aria-hidden="true">
      <path
        fill="var(--color-accent)"
        fillRule="evenodd"
        d="M25 5h50l20 20v50L75 95H25L5 75V25zM31 17 17 31v38l14 14h38l14-14V31L69 17z"
      />
      <path fill="#000" opacity=".25" d="M95 75 75 95H25l6-12h38l14-14z" />
      <path
        fill="none"
        stroke="var(--color-accent)"
        strokeWidth="7"
        strokeLinecap="round"
        strokeLinejoin="round"
        d="M27 52h9l7-17 11 30 8-17h11"
      />
    </svg>
  );
}

export function Wordmark({ className }: { className?: string }) {
  return (
    <svg viewBox="0 0 182 40" className={className} role="img" aria-label="ONYX">
      <path
        fill="none"
        stroke="var(--color-accent)"
        strokeWidth="5.5"
        strokeLinecap="square"
        strokeLinejoin="bevel"
        d="M11 4h18l7 7v18l-7 7H11l-7-7V11zM53 36V4l32 32V4M101 4l16 17 16-17M117 21v15M149 4l29 32M178 4l-29 32"
      />
    </svg>
  );
}
