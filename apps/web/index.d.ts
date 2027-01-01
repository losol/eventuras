// biome-ignore-all lint/suspicious/noExplicitAny: asset modules are untyped
declare module '*.svg' {
  const content: any;
  export const ReactComponent: any;
  export default content;
}
