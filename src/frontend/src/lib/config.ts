// Backend endpoint is injected at build time via VITE_BACKEND_ENDPOINT; falls back to production.
export const config = {
  backendEndpoint: import.meta.env.VITE_BACKEND_ENDPOINT ?? 'https://sitenexusmods3.butr.link/',
  // The demo serves mock data, staff screens included; production builds offer it only when opted in.
  demoEnabled: import.meta.env.DEV || import.meta.env.VITE_ENABLE_DEMO === 'true',
} as const;
