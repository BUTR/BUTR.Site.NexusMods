import { useEffect, useMemo, useState } from 'react';
import { ApiReferenceReact } from '@scalar/api-reference-react';
import '@scalar/api-reference-react/style.css';
import { config } from '@/lib/config';
import { getToken, isDemo } from '@/lib/auth/token';
import { getTenantHeader } from '@/lib/tenant';

// The backend serves its OpenAPI 3.0 document here (Program.cs `MapOpenApi()`).
const specUrl = `${config.backendEndpoint.replace(/\/$/, '')}/openapi/v1.json`;

// Must match the backend's OpenAPI security scheme names (`Bearer` / `Tenant`) so the embedded
// client's "Test Request" reuses the current session and tenant.
const BEARER_SCHEME = 'Bearer';
const TENANT_SCHEME = 'Tenant';

function useButrDarkMode(): boolean {
  const [dark, setDark] = useState(() => document.documentElement.classList.contains('butr-dark'));
  useEffect(() => {
    const el = document.documentElement;
    const observer = new MutationObserver(() => setDark(el.classList.contains('butr-dark')));
    observer.observe(el, { attributes: true, attributeFilter: ['class'] });
    return () => observer.disconnect();
  }, []);
  return dark;
}

export function ApiScreen() {
  const darkMode = useButrDarkMode();

  // Scalar reads forceDarkModeState only at mount, so its dark-mode/light-mode body classes are
  // toggled directly to re-theme without a remount.
  useEffect(() => {
    document.body.classList.toggle('dark-mode', darkMode);
    document.body.classList.toggle('light-mode', !darkMode);
    return () => {
      document.body.classList.remove('dark-mode', 'light-mode');
    };
  }, [darkMode]);

  const configuration = useMemo(() => {
    const token = getToken();
    return {
      url: specUrl,
      // `darkMode` only sets the initial state; `forceDarkModeState` keeps Scalar following the
      // toggle.
      forceDarkModeState: darkMode ? ('dark' as const) : ('light' as const),
      hideDarkModeToggle: true,
      agent: { disabled: true },
      mcp: { disabled: true },
      hideClientButton: true,
      // Demo tokens are not real credentials, so none is prefilled.
      authentication: {
        preferredSecurityScheme: [BEARER_SCHEME, TENANT_SCHEME],
        securitySchemes: {
          [BEARER_SCHEME]: {
            token: token && !isDemo(token) ? token.value : '',
          },
          [TENANT_SCHEME]: {
            name: 'Tenant',
            in: 'header' as const,
            value: getTenantHeader(),
          },
        },
      },
    };
  }, [darkMode]);

  return (
    <div className="h-full">
      <ApiReferenceReact configuration={configuration} />
    </div>
  );
}
