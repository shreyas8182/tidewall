/** Tiny element helper. Text is always set as text, never as HTML. */
type Child = Node | string | null | false;
export function el<K extends keyof HTMLElementTagNameMap>(tag: K, props: Record<string, unknown> = {}, ...children: Child[]): HTMLElementTagNameMap[K] {
  const node = document.createElement(tag);
  for (const [k, v] of Object.entries(props)) {
    if (k === 'class') node.className = String(v);
    else if (k === 'style') node.style.cssText = String(v);
    else if (k.startsWith('on') && typeof v === 'function') node.addEventListener(k.slice(2), v as EventListener);
    else if (typeof v === 'boolean') node.toggleAttribute(k, v);
    else node.setAttribute(k, String(v));
  }
  node.append(...children.filter((c): c is Node | string => c !== null && c !== false));
  return node;
}
/** For fixed drawings written in this repo only. */
export function drawing(svg: string): Element { const t = document.createElement('template'); t.innerHTML = svg; return t.content.firstElementChild!; }
export const points = (n: number): string => Math.round(n).toLocaleString('en-US');
