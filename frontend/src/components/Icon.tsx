// Small line icons for the menu, drawn on a grid of 24 by 24. Each value is the "d" of one SVG path.
// They are decoration: the text next to every icon already says what it is.
const paths = {
  panel: 'M4 4h7v8H4z M13 4h7v5h-7z M13 12h7v8h-7z M4 15h7v5H4z',
  incomes: 'M12 3.5a8.5 8.5 0 1 0 0 17a8.5 8.5 0 1 0 0-17z M15 9l-6 6 M9 10.5V15h4.5',
  payments: 'M12 3.5a8.5 8.5 0 1 0 0 17a8.5 8.5 0 1 0 0-17z M9 15l6-6 M10.5 9H15v4.5',
  timeline: 'M4 5v14h16 M7.5 14.5l3.5-4 3 2.5 5-6.5',
  simulator:
    'M4 7h9 M17 7h3 M13 7a2 2 0 1 0 4 0a2 2 0 1 0-4 0 M4 12h3 M11 12h9 M7 12a2 2 0 1 0 4 0a2 2 0 1 0-4 0 M4 17h10 M18 17h2 M14 17a2 2 0 1 0 4 0a2 2 0 1 0-4 0',
  categories: 'M4 4.5h7.2l8.3 8.3a1.5 1.5 0 0 1 0 2.1l-5.1 5.1a1.5 1.5 0 0 1-2.1 0L4 11.7z M8 8.4v.01',
  users:
    'M9 4.5a3.25 3.25 0 1 0 0 6.5a3.25 3.25 0 1 0 0-6.5z M3 19.5c.5-3.4 2.9-5.2 6-5.2s5.5 1.8 6 5.2 M15.5 4.8a3.25 3.25 0 0 1 0 5.9 M17.4 14.6c1.9.6 3.2 2.2 3.6 4.9',
  menu: 'M4 7h16 M4 12h16 M4 17h16',
  close: 'M6 6l12 12 M18 6L6 18',
}

export type IconName = keyof typeof paths

export function Icon({ name }: { name: IconName }) {
  return (
    <svg className="icon" viewBox="0 0 24 24" aria-hidden="true">
      <path d={paths[name]} />
    </svg>
  )
}
