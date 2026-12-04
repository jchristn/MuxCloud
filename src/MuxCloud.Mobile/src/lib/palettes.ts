/**
 * An id for a custom copy of a built-in palette (mux 3.0 `POST /palettes` needs an unused id and refuses built-in ones):
 * the built-in's id with `-custom`, numbered when taken.
 */
export function copyId(base: string, taken: string[]): string {
  const used = new Set(taken.map((x) => x.toLowerCase()));
  let id = base + '-custom';
  for (let i = 2; used.has(id.toLowerCase()); i++) id = base + '-custom-' + i;
  return id;
}
