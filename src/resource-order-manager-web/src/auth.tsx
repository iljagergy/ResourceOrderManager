import Keycloak from "keycloak-js";
import {
  createContext,
  useContext,
  useEffect,
  useMemo,
  useState,
  type ReactNode,
} from "react";
import "./auth.css";

const keycloak = new Keycloak({
  url: import.meta.env.VITE_KEYCLOAK_URL ?? "http://localhost:8080",
  realm: import.meta.env.VITE_KEYCLOAK_REALM ?? "resourceflow",
  clientId: import.meta.env.VITE_KEYCLOAK_CLIENT_ID ?? "resourceflow-web",
});

let initialization: Promise<boolean> | undefined;
const initialize = () =>
  (initialization ??= keycloak.init({
    onLoad: "login-required",
    pkceMethod: "S256",
    checkLoginIframe: false,
  }));

type AuthState = {
  ready: boolean;
  userId: string;
  username: string;
  roles: string[];
  isAdmin: boolean;
  logout: () => void;
};
const AuthContext = createContext<AuthState | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [ready, setReady] = useState(false),
    [, refresh] = useState(0);
  useEffect(() => {
    initialize()
      .then(() => setReady(true))
      .catch((error) => {
        console.error("Keycloak initialization failed", error);
        setReady(true);
      });
    const timer = window.setInterval(() => {
      if (keycloak.authenticated)
        keycloak
          .updateToken(60)
          .then(() => refresh((x) => x + 1))
          .catch(() => keycloak.login());
    }, 30_000);
    return () => window.clearInterval(timer);
  }, []);
  const roles = keycloak.realmAccess?.roles ?? [];
  const value = useMemo<AuthState>(
    () => ({
      ready,
      userId: keycloak.subject ?? "",
      username: (keycloak.tokenParsed?.preferred_username as string) ?? "User",
      roles,
      isAdmin: roles.includes("admin"),
      logout: () => {
        void keycloak.logout({ redirectUri: window.location.origin });
      },
    }),
    [ready, roles.join("|")],
  );
  if (!ready)
    return (
      <div className="auth-loading">
        <span className="brand-mark">R</span>
        <div className="spinner-border spinner-border-sm" />
        <span>Signing in to ResourceFlow...</span>
      </div>
    );
  if (!keycloak.authenticated)
    return (
      <div className="auth-loading">
        <span>Authentication is unavailable.</span>
        <button className="btn btn-primary" onClick={() => keycloak.login()}>
          Try again
        </button>
      </div>
    );
  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth() {
  const value = useContext(AuthContext);
  if (!value) throw new Error("useAuth must be used inside AuthProvider");
  return value;
}
export async function accessToken() {
  if (!keycloak.authenticated) return undefined;
  await keycloak.updateToken(30);
  return keycloak.token;
}
