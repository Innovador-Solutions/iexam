import { useState } from "react";
import { useSession } from "./auth/SessionContext";
import { P } from "./auth/permissions";
import { LoginScreen } from "./screens/LoginScreen";
import { DashboardScreen } from "./screens/DashboardScreen";
import { ExamsScreen } from "./screens/ExamsScreen";
import { QuestionBankScreen } from "./screens/QuestionBankScreen";
import { PapersScreen } from "./screens/PapersScreen";
import { RegistrationsScreen } from "./screens/RegistrationsScreen";
import { StudentsScreen } from "./screens/StudentsScreen";
import { OperationsScreen } from "./screens/OperationsScreen";
import { LiveControlScreen } from "./screens/LiveControlScreen";
import { OrganizationScreen } from "./screens/OrganizationScreen";
import { AdministrationScreen } from "./screens/AdministrationScreen";
import { AuditScreen } from "./screens/AuditScreen";

type Nav = "dashboard" | "exams" | "questions" | "papers" | "students" | "registrations" | "operations" | "livecontrol" | "organization" | "administration" | "audit";

export function App() {
  const { session, loading, logout, can } = useSession();
  const [nav, setNav] = useState<Nav>("dashboard");

  if (loading) {
    return <div className="splash">Loading…</div>;
  }
  if (!session) {
    return <LoginScreen />;
  }

  const tabs: { key: Nav; label: string; show: boolean }[] = [
    { key: "dashboard", label: "Dashboard", show: can(P.MonitoringView) },
    { key: "exams", label: "Examinations", show: can(P.ReportsView) || can(P.ExaminationsSchedule) || can(P.ExaminationsPublish) },
    { key: "questions", label: "Question bank", show: can(P.QuestionsView) },
    { key: "papers", label: "Papers", show: can(P.PapersCreate) || can(P.PapersReview) || can(P.PapersSubmit) },
    { key: "students", label: "Institution data", show: can(P.StudentsCreate) || can(P.EnrollmentsCreate) },
    { key: "registrations", label: "Registrations", show: can(P.RegistrationsApprove) || can(P.RegistrationsSubmit) },
    { key: "operations", label: "Operations", show: can(P.CredentialsGenerate) || can(P.CredentialsResend) || can(P.AdmitCardsGenerate) || can(P.AttendanceScan) || can(P.AttendanceManualOverride) },
    { key: "livecontrol", label: "Live control", show: can(P.TimeExtend) || can(P.AttemptsReopen) || can(P.AttemptsDisqualify) || can(P.IncidentsManage) },
    { key: "organization", label: "Organization", show: can(P.InstitutionsManage) || can(P.CampusesManage) || can(P.VenuesManage) || can(P.ReportsView) },
    { key: "administration", label: "Administration", show: can(P.UsersManage) || can(P.CoursesManage) || can(P.SemestersManage) || can(P.SubjectsManage) },
    { key: "audit", label: "Audit", show: can(P.AuditView) },
  ];
  const visible = tabs.filter((t) => t.show);
  const active = visible.some((t) => t.key === nav) ? nav : (visible[0]?.key ?? "dashboard");

  return (
    <div className="console">
      <aside className="sidebar">
        <div className="logo">iExam <span>Board Console</span></div>
        <nav className="nav">
          {visible.map((t) => (
            <button key={t.key} className={`nav-item ${active === t.key ? "active" : ""}`} onClick={() => setNav(t.key)}>
              {t.label}
            </button>
          ))}
        </nav>
        <div className="session-box">
          <div className="session-name">{session.name}</div>
          <div className="session-scope">{session.boardScope ? "Board scope" : `${session.institutions.length} institution(s)`}</div>
          <button className="link" onClick={() => void logout()}>Sign out</button>
        </div>
      </aside>
      <main className="content">
        {active === "dashboard" && <DashboardScreen />}
        {active === "exams" && <ExamsScreen />}
        {active === "questions" && <QuestionBankScreen />}
        {active === "papers" && <PapersScreen />}
        {active === "students" && <StudentsScreen />}
        {active === "registrations" && <RegistrationsScreen />}
        {active === "operations" && <OperationsScreen />}
        {active === "livecontrol" && <LiveControlScreen />}
        {active === "organization" && <OrganizationScreen />}
        {active === "administration" && <AdministrationScreen />}
        {active === "audit" && <AuditScreen />}
        {visible.length === 0 && <div className="card">You do not have access to any console sections.</div>}
      </main>
    </div>
  );
}
