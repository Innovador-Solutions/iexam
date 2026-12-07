import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from "react";
import { ApiException, api } from "../api/client";
import type { AdminSession, LoginResponse } from "../api/types";

interface SessionCtx {
  session: AdminSession | null;
  loading: boolean;
  login: (userName: string, password: string) => Promise<LoginResponse>;
  refresh: () => Promise<void>;
  logout: () => Promise<void>;
}

const Ctx = createContext<SessionCtx | null>(null);

export function SessionProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<AdminSession | null>(null);
  const [loading, setLoading] = useState(true);

  const refresh = useCallback(async () => {
    try {
      setSession(await api.me());
    } catch {
      setSession(null);
    } finally {
      setLoading(false);
    }
  }, []);

  useEffect(() => {
    void refresh();
  }, [refresh]);

  // Password is only step one — a session is established by the second factor, after which App refreshes.
  const login = useCallback((userName: string, password: string) => api.login(userName, password), []);

  const logout = useCallback(async () => {
    try {
      await api.logout();
    } catch (e) {
      if (!(e instanceof ApiException)) throw e;
    }
    setSession(null);
  }, []);

  const value = useMemo<SessionCtx>(() => ({ session, loading, login, refresh, logout }), [session, loading, login, refresh, logout]);
  return <Ctx.Provider value={value}>{children}</Ctx.Provider>;
}

export function useSession(): SessionCtx {
  const ctx = useContext(Ctx);
  if (!ctx) throw new Error("useSession must be used within SessionProvider");
  return ctx;
}
