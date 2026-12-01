import axios from "axios";
import { toast } from "sonner";
import type { LoginResponse } from "../types/auth";

const baseURL = import.meta.env.VITE_API_URL?.trim() || "/api";

export const api = axios.create({
  baseURL,
  withCredentials: true,
  headers: { Accept: "application/json" },
  timeout: 20_000,
});

let unauthorizedHandler: (() => void) | undefined;
let sessionGeneration = 0;

export function setUnauthorizedHandler(handler: (() => void) | undefined) {
  unauthorizedHandler = handler;
}

api.interceptors.request.use((config) => {
  const token = accessToken;
  if (token) config.headers.Authorization = `Bearer ${token}`;
  return config;
});

let accessToken: string | null = null;
let refreshPromise: Promise<LoginResponse> | null = null;

export function setAccessToken(token: string | null) {
  accessToken = token;
  if (token === null) sessionGeneration++;
}

export function refreshAccessToken() {
  if (!refreshPromise) {
    const generation = sessionGeneration;
    const request = axios.post<LoginResponse>(`${baseURL}/auth/refresh`, {}, {
      withCredentials: true,
      timeout: 20_000,
      headers: { Accept: "application/json" },
    }).then(({ data }) => {
      if (generation !== sessionGeneration) throw new axios.CanceledError("The local session was cleared.");
      setAccessToken(data.accessToken);
      return data;
    });
    refreshPromise = request.finally(() => {
      if (refreshPromise === trackedRequest) refreshPromise = null;
    });
    const trackedRequest = refreshPromise;
  }
  return refreshPromise;
}

function showConnectionFailure() {
  toast.error("Sin conexión con el servidor", {
    id: "server-connection-lost",
    description: "La operación no se confirmó. Revisa la conexión y vuelve a intentarlo.",
    duration: 7000,
  });
}

api.interceptors.response.use(
  (response) => {
    toast.dismiss("server-connection-lost");
    return response;
  },
  async (error: unknown) => {
    if (axios.isAxiosError(error)) {
      const status = error.response?.status;
      const requestPath = error.config?.url ?? "";
      const config = error.config as (typeof error.config & { _authRetried?: boolean }) | undefined;
      if (!error.response || status === 408 || status === 503 || (status !== undefined && status >= 500))
        showConnectionFailure();

      if (status === 401 && config && !config._authRetried
        && !["/auth/login", "/auth/refresh", "/auth/logout"].some((path) => requestPath.endsWith(path))) {
        config._authRetried = true;
        try {
          await refreshAccessToken();
          return api(config);
        } catch (refreshError) {
          if (axios.isAxiosError(refreshError) && refreshError.response?.status === 401)
            unauthorizedHandler?.();
          else if (axios.isAxiosError(refreshError) && (!refreshError.response || refreshError.response.status >= 500))
            showConnectionFailure();
          else if (axios.isAxiosError(refreshError) && refreshError.response?.status === 403)
            toast.error("No se pudo renovar la sesión", { description: "El servidor rechazó la solicitud. Tu sesión no se cerró; vuelve a intentar." });
          return Promise.reject(error);
        }
      }
      if (status === 401 && config?._authRetried) {
        unauthorizedHandler?.();
      }
      if (status === 403) {
        toast.error("Acceso denegado", {
          description: "Tu cuenta no tiene permiso para realizar esta acción.",
        });
      }
    }
    return Promise.reject(error);
  },
);

export function getApiErrorMessage(error: unknown, fallback: string) {
  if (axios.isAxiosError<{ detail?: string; title?: string }>(error)) {
    return error.response?.data?.detail || error.response?.data?.title || fallback;
  }
  return fallback;
}
