import { createContext, useCallback, useContext, useEffect, useMemo, useState, type ReactNode } from "react";
import { ApiException, api } from "../api/client";
import type { LoginResponse, Session } from "../api/types";

interface SessionCtx {
  session: Session | null;
  loading: boolean;
  login: (userName: string, password: string) => Promise<LoginResponse>;
  refresh: () => Promise<void>;
  logout: () => Promise<void>;
  can: (permission: string) => boolean;
}

const Ctx = createContext<SessionCtx | null>(null);

export function SessionProvider({ children }: { children: ReactNode }) {
  const [session, setSession] = useState<Session | null>(null);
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

  const login = useCallback(
    async (userName: string, password: string) => {
      const res = await api.login(userName, password);
      if (res.status === "ok") {
        setSession(await api.me());
      }
      return res;
    },
    [],
  );

  const logout = useCallback(async () => {
    try {
      await api.logout();
    } catch (e) {
      if (!(e instanceof ApiException)) throw e;
    }
    setSession(null);
  }, []);

  const can = useCallback(
    (permission: string) => !!session && session.permissions.includes(permission),
    [session],
  );

  const value = useMemo<SessionCtx>(() => ({ session, loading, login, refresh, logout, can }), [session, loading, login, refresh, logout, can]);
  return <Ctx.Provider value={value}>{children}</Ctx.Provider>;
}

export function useSession(): SessionCtx {
  const ctx = useContext(Ctx);
  if (!ctx) throw new Error("useSession must be used within SessionProvider");
  return ctx;
}
