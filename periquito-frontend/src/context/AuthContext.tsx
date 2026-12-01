import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
  type PropsWithChildren,
} from "react";
import axios from "axios";
import { toast } from "sonner";
import { authService } from "../services/authService";
import { setAccessToken, setUnauthorizedHandler } from "../services/api";
import type { AuthUser } from "../types/auth";

interface AuthContextValue {
  user: AuthUser | null;
  token: string | null;
  isAuthenticated: boolean;
  isInitializing: boolean;
  connectionUnavailable: boolean;
  login: (username: string, password: string) => Promise<AuthUser>;
  logout: (message?: string) => void;
  verifySession: () => Promise<void>;
  retrySession: () => Promise<void>;
}

const AuthContext = createContext<AuthContextValue | undefined>(undefined);

function isAuthenticationFailure(error: unknown) {
  return axios.isAxiosError(error) && error.response?.status === 401;
}

export function AuthProvider({ children }: PropsWithChildren) {
  const [user, setUser] = useState<AuthUser | null>(null);
  const [token, setToken] = useState<string | null>(null);
  const [isInitializing, setIsInitializing] = useState(true);
  const [connectionUnavailable, setConnectionUnavailable] = useState(false);

  const clearLocalSession = useCallback(() => {
    setAccessToken(null);
    setToken(null);
    setUser(null);
  }, []);

  const logout = useCallback((message?: string) => {
    clearLocalSession();
    setConnectionUnavailable(false);
    void authService.logout().then(() => {
      if (message) toast.info(message);
    }).catch(() => {
      toast.error("La sesión se cerró en este dispositivo", {
        description: "No se pudo confirmar la revocación en el servidor. Conéctate y vuelve a iniciar sesión.",
      });
    });
  }, [clearLocalSession]);

  const restoreSession = useCallback(async () => {
    setIsInitializing(true);
    try {
      const refreshed = await authService.refresh();
      setAccessToken(refreshed.accessToken);
      setToken(refreshed.accessToken);
      const fallbackUser: AuthUser = refreshed.user;
      try {
        const current = await authService.me();
        setUser({ ...fallbackUser, id: current.id, username: current.username, role: current.role });
        setConnectionUnavailable(false);
      } catch (error) {
        if (isAuthenticationFailure(error)) {
          clearLocalSession();
          setConnectionUnavailable(false);
        } else {
          setUser(fallbackUser);
          setConnectionUnavailable(true);
        }
      }
    } catch (error) {
      if (isAuthenticationFailure(error)) {
        clearLocalSession();
        setConnectionUnavailable(false);
      } else {
        setConnectionUnavailable(true);
      }
    } finally {
      setIsInitializing(false);
    }
  }, [clearLocalSession]);

  const verifySession = useCallback(async () => {
    if (!token) return;
    const current = await authService.me();
    setUser((previous) => previous
      ? { ...previous, id: current.id, username: current.username, role: current.role }
      : null);
  }, [token]);

  const login = useCallback(async (username: string, password: string) => {
    const result = await authService.login(username, password);
    setAccessToken(result.accessToken);
    setToken(result.accessToken);
    try {
      const current = await authService.me();
      const authenticatedUser: AuthUser = {
        id: current.id,
        username: current.username,
        fullName: result.user.fullName,
        role: current.role,
      };
      setUser(authenticatedUser);
      setConnectionUnavailable(false);
      return authenticatedUser;
    } catch (error) {
      clearLocalSession();
      throw error;
    }
  }, [clearLocalSession]);

  const retrySession = useCallback(async () => {
    await restoreSession();
  }, [restoreSession]);

  useEffect(() => {
    void restoreSession();
  }, [restoreSession]);

  useEffect(() => {
    setUnauthorizedHandler(() => logout("La sesión dejó de ser válida. Inicia sesión nuevamente."));
    return () => setUnauthorizedHandler(undefined);
  }, [logout]);

  const value = useMemo<AuthContextValue>(() => ({
    user,
    token,
    isAuthenticated: Boolean(user && token),
    isInitializing,
    connectionUnavailable,
    login,
    logout,
    verifySession,
    retrySession,
  }), [user, token, isInitializing, connectionUnavailable, login, logout, verifySession, retrySession]);

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>;
}

export function useAuth() {
  const value = useContext(AuthContext);
  if (!value) throw new Error("useAuth must be used within AuthProvider.");
  return value;
}
