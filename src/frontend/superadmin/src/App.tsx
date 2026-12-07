import { useState } from "react";
import { useSession } from "./auth/SessionContext";
import { LoginScreen } from "./screens/LoginScreen";
import { OverviewScreen } from "./screens/OverviewScreen";
import { AdministratorsScreen } from "./screens/AdministratorsScreen";
import { InstitutionsScreen } from "./screens/InstitutionsScreen";
import { AuditScreen } from "./screens/AuditScreen";

type Nav = "overview" | "administrators" | "institutions" | "audit";

const TABS: { key: Nav; label: string }[] = [
  { key: "overview", label: "Overview" },
  { key: "administrators", label: "Administrators" },
  { key: "institutions", label: "Institutions" },
  { key: "audit", label: "Audit" },
];

export function App() {
  const { session, loading, logout } = useSession();
  const [nav, setNav] = useState<Nav>("overview");

  if (loading) {
    return <div className="splash">Loading…</div>;
  }
  if (!session) {
    return <LoginScreen />;
  }

  return (
    <div className="console">
      <aside className="sidebar">
        <div className="logo">iExam <span>Super Admin</span></div>
        <span className="platform-chip">Platform</span>
        <nav className="nav">
          {TABS.map((t) => (
            <button key={t.key} className={`nav-item ${nav === t.key ? "active" : ""}`} onClick={() => setNav(t.key)}>
              {t.label}
            </button>
          ))}
        </nav>
        <div className="session-box">
          <div className="session-name">{session.fullName || session.userName}</div>
          <div className="session-scope">{session.isBreakGlass ? "Break-glass admin" : "Platform admin"}</div>
          <button className="link" onClick={() => void logout()}>Sign out</button>
        </div>
      </aside>
      <main className="content">
        {nav === "overview" && <OverviewScreen />}
        {nav === "administrators" && <AdministratorsScreen currentUserName={session.userName} />}
        {nav === "institutions" && <InstitutionsScreen />}
        {nav === "audit" && <AuditScreen />}
      </main>
    </div>
  );
}
