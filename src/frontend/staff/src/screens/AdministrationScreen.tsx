import { useCallback, useEffect, useState } from "react";
import type { ReactNode } from "react";
import { ApiException, api } from "../api/client";
import type {
  CourseRow,
  CourseVersionDetailRow,
  InstitutionDto,
  QualificationType,
  RoleDto,
  SemesterRow,
  SemesterSubjectRow,
  StaffUserDto,
  SubjectRow,
} from "../api/types";
import { useSession } from "../auth/SessionContext";
import { P } from "../auth/permissions";

type Sub = "users" | "roles" | "academic";

export function AdministrationScreen() {
  const { can } = useSession();
  const subs: { key: Sub; label: string; show: boolean }[] = [
    { key: "users", label: "Users", show: can(P.UsersManage) },
    { key: "roles", label: "Roles", show: can(P.UsersManage) },
    { key: "academic", label: "Academic", show: can(P.CoursesManage) || can(P.SemestersManage) || can(P.SubjectsManage) },
  ];
  const visible = subs.filter((s) => s.show);
  const [sub, setSub] = useState<Sub>(visible[0]?.key ?? "users");
  const active = visible.some((s) => s.key === sub) ? sub : (visible[0]?.key ?? "users");

  return (
    <div className="screen">
      <header className="screen-head"><h1>Administration</h1></header>
      <div className="tabs">
        {visible.map((s) => (
          <button key={s.key} className={`tab ${active === s.key ? "active" : ""}`} onClick={() => setSub(s.key)}>{s.label}</button>
        ))}
      </div>
      {active === "users" && <UsersPanel />}
      {active === "roles" && <RolesPanel />}
      {active === "academic" && <AcademicPanel canManage={can(P.CoursesManage)} />}
    </div>
  );
}

// ================= Users =================
function UsersPanel() {
  const [users, setUsers] = useState<StaffUserDto[] | null>(null);
  const [roles, setRoles] = useState<RoleDto[]>([]);
  const [institutions, setInstitutions] = useState<InstitutionDto[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [showCreate, setShowCreate] = useState(false);
  const [manageUser, setManageUser] = useState<StaffUserDto | null>(null);

  const load = useCallback(async () => {
    setError(null);
    try {
      const [u, r, inst] = await Promise.all([api.users(), api.roles(), api.institutions(1, 200)]);
      setUsers(u);
      setRoles(r);
      setInstitutions(inst.items);
      setManageUser((cur) => (cur ? u.find((x) => x.id === cur.id) ?? null : null));
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not load users.");
    }
  }, []);
  useEffect(() => { void load(); }, [load]);

  async function toggleStatus(u: StaffUserDto) {
    setError(null); setNotice(null);
    try {
      await api.setUserStatus(u.id, u.status === "Active" ? "Disabled" : "Active");
      setNotice(`${u.userName} ${u.status === "Active" ? "disabled" : "enabled"}.`);
      await load();
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Action failed.");
    }
  }

  return (
    <div className="panel" style={{ marginTop: 14 }}>
      <div className="sittings-head">
        <h3 style={{ marginTop: 0 }}>Staff users {users && <span className="muted small">({users.length})</span>}</h3>
        <button className="sm primary" onClick={() => setShowCreate(true)}>Add user</button>
      </div>
      {error && <p className="error">{error}</p>}
      {notice && <p className="notice">{notice}</p>}
      {users === null ? <p className="muted">Loading…</p> : users.length === 0 ? <p className="muted">No users yet.</p> : (
        <div className="table-wrap">
          <table className="table compact">
            <thead><tr><th>Username</th><th>Name</th><th>Home</th><th>Roles</th><th>Status</th><th></th></tr></thead>
            <tbody>
              {users.map((u) => (
                <tr key={u.id}>
                  <td className="strong nowrap">{u.userName}</td>
                  <td>{u.fullName}</td>
                  <td className="muted small">{u.institutionName ?? "Board"}</td>
                  <td>
                    {u.roles.length === 0 ? <span className="muted small">none</span> :
                      u.roles.map((r) => <span key={r.publicId} className="badge sm" style={{ marginRight: 4 }}>{r.roleName} · {r.scopeType === "Board" ? "Board" : r.institutionName ?? "Inst"}</span>)}
                  </td>
                  <td><span className={`badge ${u.status === "Active" ? "badge-ok" : "badge-bad"}`}>{u.status}</span></td>
                  <td className="nowrap">
                    <button className="sm" onClick={() => setManageUser(u)}>Roles</button>
                    <button className="sm" onClick={() => void toggleStatus(u)}>{u.status === "Active" ? "Disable" : "Enable"}</button>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {showCreate && (
        <CreateUser institutions={institutions} onClose={() => setShowCreate(false)}
          onDone={(msg) => { setShowCreate(false); setNotice(msg); void load(); }} />
      )}
      {manageUser && (
        <ManageRoles user={manageUser} roles={roles} institutions={institutions}
          onClose={() => setManageUser(null)} onChanged={load} />
      )}
    </div>
  );
}

function CreateUser({ institutions, onClose, onDone }: { institutions: InstitutionDto[]; onClose: () => void; onDone: (msg: string) => void }) {
  const [userName, setUserName] = useState("");
  const [fullName, setFullName] = useState("");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [institutionPublicId, setInstitutionPublicId] = useState("");
  const [designation, setDesignation] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function submit() {
    if (!userName.trim() || !fullName.trim() || !password) { setError("Username, full name and password are required."); return; }
    setBusy(true); setError(null);
    try {
      await api.createUser({
        userName: userName.trim(), fullName: fullName.trim(),
        email: email.trim() || undefined, password,
        institutionPublicId: institutionPublicId || undefined,
        designation: designation.trim() || undefined,
      });
      onDone(`User ${userName.trim()} created.`);
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Create failed.");
      setBusy(false);
    }
  }

  return (
    <div className="modal-backdrop" role="dialog" aria-modal="true">
      <div className="modal card">
        <h2>Add staff user</h2>
        <p className="muted small">Assign roles after creating the account. Board users leave the home institution blank.</p>
        {error && <p className="error">{error}</p>}
        <div className="grid2">
          <label className="block"><span>Username</span><input value={userName} onChange={(e) => setUserName(e.target.value)} /></label>
          <label className="block"><span>Full name</span><input value={fullName} onChange={(e) => setFullName(e.target.value)} /></label>
          <label className="block"><span>Email</span><input type="email" value={email} onChange={(e) => setEmail(e.target.value)} /></label>
          <label className="block"><span>Designation</span><input value={designation} onChange={(e) => setDesignation(e.target.value)} /></label>
          <label className="block"><span>Temporary password</span><input type="text" value={password} onChange={(e) => setPassword(e.target.value)} /></label>
          <label className="block"><span>Home institution</span>
            <select value={institutionPublicId} onChange={(e) => setInstitutionPublicId(e.target.value)}>
              <option value="">Board (none)</option>
              {institutions.map((i) => <option key={i.publicId} value={i.publicId}>{i.code} — {i.name}</option>)}
            </select>
          </label>
        </div>
        <div className="modal-actions">
          <button onClick={onClose}>Cancel</button>
          <button className="primary" disabled={busy} onClick={() => void submit()}>{busy ? "Creating…" : "Create"}</button>
        </div>
      </div>
    </div>
  );
}

function ManageRoles({ user, roles, institutions, onClose, onChanged }: {
  user: StaffUserDto; roles: RoleDto[]; institutions: InstitutionDto[]; onClose: () => void; onChanged: () => Promise<void>;
}) {
  const [rolePublicId, setRolePublicId] = useState("");
  const [scopeType, setScopeType] = useState<"Board" | "Institution">("Board");
  const [institutionPublicId, setInstitutionPublicId] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function assign() {
    if (!rolePublicId) { setError("Select a role."); return; }
    if (scopeType === "Institution" && !institutionPublicId) { setError("Select an institution for Institution scope."); return; }
    setBusy(true); setError(null);
    try {
      await api.assignRole(user.id, { rolePublicId, scopeType, institutionPublicId: scopeType === "Institution" ? institutionPublicId : undefined });
      setRolePublicId("");
      await onChanged();
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Assign failed.");
    } finally { setBusy(false); }
  }

  async function revoke(assignmentPublicId: string) {
    setBusy(true); setError(null);
    try {
      await api.revokeRole(user.id, assignmentPublicId);
      await onChanged();
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Revoke failed.");
    } finally { setBusy(false); }
  }

  return (
    <div className="modal-backdrop" role="dialog" aria-modal="true">
      <div className="modal card" style={{ maxWidth: 620, width: "92vw" }}>
        <h2>Roles — {user.userName}</h2>
        {error && <p className="error">{error}</p>}
        {user.roles.length === 0 ? <p className="muted">No roles assigned.</p> : (
          <table className="table compact"><tbody>
            {user.roles.map((r) => (
              <tr key={r.publicId}>
                <td className="strong">{r.roleName}</td>
                <td className="muted small">{r.scopeType === "Board" ? "Board scope" : (r.institutionName ?? "Institution")}</td>
                <td className="nowrap"><button className="sm danger" disabled={busy} onClick={() => void revoke(r.publicId)}>Revoke</button></td>
              </tr>
            ))}
          </tbody></table>
        )}
        <h3 style={{ marginTop: 16 }}>Assign a role</h3>
        <div className="grid2">
          <label className="block"><span>Role</span>
            <select value={rolePublicId} onChange={(e) => setRolePublicId(e.target.value)}>
              <option value="">Select…</option>
              {roles.map((r) => <option key={r.publicId} value={r.publicId}>{r.name} ({r.level})</option>)}
            </select>
          </label>
          <label className="block"><span>Scope</span>
            <select value={scopeType} onChange={(e) => setScopeType(e.target.value as "Board" | "Institution")}>
              <option value="Board">Board</option>
              <option value="Institution">Institution</option>
            </select>
          </label>
          {scopeType === "Institution" && (
            <label className="block"><span>Institution</span>
              <select value={institutionPublicId} onChange={(e) => setInstitutionPublicId(e.target.value)}>
                <option value="">Select…</option>
                {institutions.map((i) => <option key={i.publicId} value={i.publicId}>{i.code} — {i.name}</option>)}
              </select>
            </label>
          )}
        </div>
        <div className="modal-actions">
          <button onClick={onClose}>Close</button>
          <button className="primary" disabled={busy} onClick={() => void assign()}>{busy ? "Assigning…" : "Assign role"}</button>
        </div>
      </div>
    </div>
  );
}

// ================= Roles (read-only) =================
function RolesPanel() {
  const [roles, setRoles] = useState<RoleDto[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  useEffect(() => {
    api.roles().then(setRoles).catch((e) => setError(e instanceof ApiException ? e.message : "Could not load roles."));
  }, []);
  return (
    <div className="panel" style={{ marginTop: 14 }}>
      <h3 style={{ marginTop: 0 }}>Roles</h3>
      <p className="muted small">System roles are seeded and cannot be deleted. Assign them to users on the Users tab.</p>
      {error && <p className="error">{error}</p>}
      {roles === null ? <p className="muted">Loading…</p> : (
        <div className="table-wrap">
          <table className="table compact">
            <thead><tr><th>Role</th><th>Code</th><th>Level</th><th className="num">Permissions</th><th>Type</th></tr></thead>
            <tbody>
              {roles.map((r) => (
                <tr key={r.publicId}>
                  <td className="strong">{r.name}</td>
                  <td className="muted small">{r.code}</td>
                  <td>{r.level}</td>
                  <td className="num">{r.permissionCount}</td>
                  <td>{r.isSystem ? <span className="badge sm">System</span> : <span className="badge sm">Custom</span>}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
    </div>
  );
}

// ================= Academic master data =================
const QUALIFICATIONS: { value: QualificationType; label: string }[] = [
  { value: 0, label: "Certificate" }, { value: 1, label: "Diploma" },
  { value: 2, label: "Advanced Diploma" }, { value: 3, label: "Other" },
];
const num = (s: string) => (s.trim() === "" ? 0 : Number(s));

function AcademicPanel({ canManage }: { canManage: boolean }) {
  const [courses, setCourses] = useState<CourseRow[] | null>(null);
  const [course, setCourse] = useState<CourseRow | null>(null);
  const [versions, setVersions] = useState<CourseVersionDetailRow[] | null>(null);
  const [version, setVersion] = useState<CourseVersionDetailRow | null>(null);
  const [semesters, setSemesters] = useState<SemesterRow[] | null>(null);
  const [semester, setSemester] = useState<SemesterRow | null>(null);
  const [mapped, setMapped] = useState<SemesterSubjectRow[] | null>(null);
  const [subjects, setSubjects] = useState<SubjectRow[]>([]);
  const [error, setError] = useState<string | null>(null);

  const fail = (e: unknown, m: string) => setError(e instanceof ApiException ? e.message : m);

  const loadCourses = useCallback(async () => {
    try { setCourses(await api.courses()); } catch (e) { fail(e, "Could not load courses."); }
  }, []);
  const loadSubjects = useCallback(async () => {
    try { setSubjects(await api.subjects()); } catch { /* subjects need subjects.manage */ }
  }, []);
  useEffect(() => { void loadCourses(); void loadSubjects(); }, [loadCourses, loadSubjects]);

  const selectCourse = async (c: CourseRow) => {
    setCourse(c); setVersion(null); setSemesters(null); setSemester(null); setMapped(null); setVersions(null);
    try { setVersions(await api.courseVersionsFor(c.publicId)); } catch (e) { fail(e, "Could not load versions."); }
  };
  const selectVersion = async (v: CourseVersionDetailRow) => {
    setVersion(v); setSemester(null); setMapped(null); setSemesters(null);
    try { setSemesters(await api.courseVersionSemesters(v.publicId)); } catch (e) { fail(e, "Could not load semesters."); }
  };
  const selectSemester = async (s: SemesterRow) => {
    setSemester(s); setMapped(null);
    try { setMapped(await api.semesterSubjects(s.publicId)); } catch (e) { fail(e, "Could not load mapped subjects."); }
  };

  return (
    <div style={{ marginTop: 14 }}>
      {error && <p className="error">{error}</p>}
      <div className="split">
        {/* Courses → Versions → Semesters cascade */}
        <section className="panel">
          <Cascade title="Courses"
            items={courses} selectedId={course?.publicId}
            render={(c: CourseRow) => <><span className="strong">{c.code}</span> <span className="muted small">{c.title}</span></>}
            onSelect={selectCourse} idOf={(c: CourseRow) => c.publicId} empty="No courses yet." />
          {canManage && <NewCourse onDone={loadCourses} />}

          {course && (<>
            <hr className="sep" />
            <Cascade title={`Versions of ${course.code}`}
              items={versions} selectedId={version?.publicId}
              render={(v: CourseVersionDetailRow) => <><span className="strong">v{v.versionNo}</span> <span className="muted small">{v.status} · {v.semesterCount} sem · from {v.effectiveFrom}</span></>}
              onSelect={selectVersion} idOf={(v: CourseVersionDetailRow) => v.publicId} empty="No versions yet." />
            {canManage && <NewVersion coursePublicId={course.publicId} onDone={() => selectCourse(course)} />}
          </>)}

          {version && (<>
            <hr className="sep" />
            <Cascade title={`Semesters of v${version.versionNo}`}
              items={semesters} selectedId={semester?.publicId}
              render={(s: SemesterRow) => <><span className="strong">S{s.number}</span> <span className="muted small">{s.title} · pass {s.passingPercent}%</span></>}
              onSelect={selectSemester} idOf={(s: SemesterRow) => s.publicId} empty="No semesters yet." />
            {canManage && <NewSemester courseVersionPublicId={version.publicId} onDone={() => selectVersion(version)} />}
          </>)}
        </section>

        {/* Semester subjects + Subject catalogue */}
        <section className="panel">
          <h3 style={{ marginTop: 0 }}>Semester subjects {semester && <span className="muted small">— S{semester.number} {semester.title}</span>}</h3>
          {!semester ? <p className="muted">Select a semester to view and map its subjects.</p> : mapped === null ? <p className="muted">Loading…</p> : (
            <>
              {mapped.length === 0 ? <p className="muted">No subjects mapped yet.</p> : (
                <table className="table compact">
                  <thead><tr><th>Code</th><th>Subject</th><th className="num">Weight</th><th className="num">Order</th></tr></thead>
                  <tbody>
                    {mapped.map((m) => (
                      <tr key={m.publicId}><td className="strong">{m.code}</td><td>{m.title}</td><td className="num">{m.weightage}</td><td className="num">{m.displayOrder}</td></tr>
                    ))}
                  </tbody>
                </table>
              )}
              {canManage && <MapSubject semesterPublicId={semester.publicId} subjects={subjects} mapped={mapped} onDone={() => selectSemester(semester)} />}
            </>
          )}

          <hr className="sep" />
          <h3>Subjects catalogue <span className="muted small">({subjects.length})</span></h3>
          {subjects.length > 0 && (
            <div className="table-wrap" style={{ maxHeight: 180, overflow: "auto" }}>
              <table className="table compact">
                <tbody>{subjects.map((s) => <tr key={s.publicId}><td className="strong">{s.code}</td><td>{s.title}</td><td className="num muted small">{s.maxMarks}/{s.passingMarks}</td></tr>)}</tbody>
              </table>
            </div>
          )}
          {canManage && <NewSubject onDone={loadSubjects} />}
        </section>
      </div>
    </div>
  );
}

function Cascade<T>({ title, items, selectedId, render, onSelect, idOf, empty }: {
  title: string; items: T[] | null; selectedId: string | undefined;
  render: (item: T) => ReactNode; onSelect: (item: T) => void; idOf: (item: T) => string; empty: string;
}) {
  return (
    <div>
      <h3 style={{ marginTop: 0 }}>{title}</h3>
      {items === null ? <p className="muted">Loading…</p> : items.length === 0 ? <p className="muted">{empty}</p> : (
        <ul className="exam-list">
          {items.map((it) => (
            <li key={idOf(it)}>
              <button className={`exam-row ${selectedId === idOf(it) ? "active" : ""}`} onClick={() => onSelect(it)}>{render(it)}</button>
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}

function AddError({ error }: { error: string | null }) { return error ? <p className="error small">{error}</p> : null; }

function NewCourse({ onDone }: { onDone: () => Promise<void> }) {
  const [code, setCode] = useState(""); const [title, setTitle] = useState("");
  const [qt, setQt] = useState<QualificationType>(1);
  const [busy, setBusy] = useState(false); const [error, setError] = useState<string | null>(null);
  async function add() {
    if (!code.trim() || !title.trim()) { setError("Code and title required."); return; }
    setBusy(true); setError(null);
    try { await api.createCourse({ code: code.trim(), title: title.trim(), qualificationType: qt }); setCode(""); setTitle(""); await onDone(); }
    catch (e) { setError(e instanceof ApiException ? e.message : "Add failed."); } finally { setBusy(false); }
  }
  return (
    <div className="add-row">
      <AddError error={error} />
      <input className="mini-wide" placeholder="Code" value={code} onChange={(e) => setCode(e.target.value)} />
      <input className="mini-wide" placeholder="Title" value={title} onChange={(e) => setTitle(e.target.value)} />
      <select value={qt} onChange={(e) => setQt(Number(e.target.value) as QualificationType)}>{QUALIFICATIONS.map((q) => <option key={q.value} value={q.value}>{q.label}</option>)}</select>
      <button className="sm primary" disabled={busy} onClick={() => void add()}>Add course</button>
    </div>
  );
}

function NewVersion({ coursePublicId, onDone }: { coursePublicId: string; onDone: () => Promise<void> }) {
  const [versionNo, setVersionNo] = useState("1"); const [effectiveFrom, setEffectiveFrom] = useState("");
  const [semesterCount, setSemesterCount] = useState("6");
  const [busy, setBusy] = useState(false); const [error, setError] = useState<string | null>(null);
  async function add() {
    if (!effectiveFrom) { setError("Effective-from date required."); return; }
    setBusy(true); setError(null);
    try { await api.createCourseVersion(coursePublicId, { versionNo: num(versionNo), effectiveFrom, semesterCount: num(semesterCount) }); await onDone(); }
    catch (e) { setError(e instanceof ApiException ? e.message : "Add failed."); } finally { setBusy(false); }
  }
  return (
    <div className="add-row">
      <AddError error={error} />
      <input className="mini" type="number" min={1} placeholder="v#" value={versionNo} onChange={(e) => setVersionNo(e.target.value)} />
      <input className="mini-wide" type="date" value={effectiveFrom} onChange={(e) => setEffectiveFrom(e.target.value)} />
      <input className="mini" type="number" min={1} placeholder="sems" value={semesterCount} onChange={(e) => setSemesterCount(e.target.value)} />
      <button className="sm primary" disabled={busy} onClick={() => void add()}>Add version</button>
    </div>
  );
}

function NewSemester({ courseVersionPublicId, onDone }: { courseVersionPublicId: string; onDone: () => Promise<void> }) {
  const [number, setNumber] = useState("1"); const [title, setTitle] = useState(""); const [passingPercent, setPassingPercent] = useState("50");
  const [busy, setBusy] = useState(false); const [error, setError] = useState<string | null>(null);
  async function add() {
    if (!title.trim()) { setError("Title required."); return; }
    setBusy(true); setError(null);
    try { await api.createSemester(courseVersionPublicId, { number: num(number), title: title.trim(), passingPercent: num(passingPercent) }); setTitle(""); await onDone(); }
    catch (e) { setError(e instanceof ApiException ? e.message : "Add failed."); } finally { setBusy(false); }
  }
  return (
    <div className="add-row">
      <AddError error={error} />
      <input className="mini" type="number" min={1} placeholder="#" value={number} onChange={(e) => setNumber(e.target.value)} />
      <input className="mini-wide" placeholder="Title" value={title} onChange={(e) => setTitle(e.target.value)} />
      <input className="mini" type="number" min={0} max={100} placeholder="pass%" value={passingPercent} onChange={(e) => setPassingPercent(e.target.value)} />
      <button className="sm primary" disabled={busy} onClick={() => void add()}>Add semester</button>
    </div>
  );
}

function NewSubject({ onDone }: { onDone: () => Promise<void> }) {
  const [code, setCode] = useState(""); const [title, setTitle] = useState(""); const [maxMarks, setMaxMarks] = useState("100"); const [passingMarks, setPassingMarks] = useState("50");
  const [busy, setBusy] = useState(false); const [error, setError] = useState<string | null>(null);
  async function add() {
    if (!code.trim() || !title.trim()) { setError("Code and title required."); return; }
    setBusy(true); setError(null);
    try { await api.createSubject({ code: code.trim(), title: title.trim(), maxMarks: num(maxMarks), passingMarks: num(passingMarks) }); setCode(""); setTitle(""); await onDone(); }
    catch (e) { setError(e instanceof ApiException ? e.message : "Add failed (needs subjects.manage)."); } finally { setBusy(false); }
  }
  return (
    <div className="add-row">
      <AddError error={error} />
      <input className="mini-wide" placeholder="Code" value={code} onChange={(e) => setCode(e.target.value)} />
      <input className="mini-wide" placeholder="Title" value={title} onChange={(e) => setTitle(e.target.value)} />
      <input className="mini" type="number" placeholder="max" value={maxMarks} onChange={(e) => setMaxMarks(e.target.value)} />
      <input className="mini" type="number" placeholder="pass" value={passingMarks} onChange={(e) => setPassingMarks(e.target.value)} />
      <button className="sm primary" disabled={busy} onClick={() => void add()}>Add subject</button>
    </div>
  );
}

function MapSubject({ semesterPublicId, subjects, mapped, onDone }: {
  semesterPublicId: string; subjects: SubjectRow[]; mapped: SemesterSubjectRow[]; onDone: () => Promise<void>;
}) {
  const [subjectPublicId, setSubjectPublicId] = useState("");
  const [weightage, setWeightage] = useState("25");
  const [busy, setBusy] = useState(false); const [error, setError] = useState<string | null>(null);
  const mappedIds = new Set(mapped.map((m) => m.publicId));
  const available = subjects.filter((s) => !mappedIds.has(s.publicId));
  async function add() {
    if (!subjectPublicId) { setError("Select a subject."); return; }
    setBusy(true); setError(null);
    try {
      await api.mapSemesterSubject(semesterPublicId, { subjectPublicId, weightage: num(weightage), isExamEligible: true, displayOrder: mapped.length });
      setSubjectPublicId(""); await onDone();
    } catch (e) { setError(e instanceof ApiException ? e.message : "Map failed."); } finally { setBusy(false); }
  }
  return (
    <div className="add-row">
      <AddError error={error} />
      <select value={subjectPublicId} onChange={(e) => setSubjectPublicId(e.target.value)}>
        <option value="">Map a subject…</option>
        {available.map((s) => <option key={s.publicId} value={s.publicId}>{s.code} — {s.title}</option>)}
      </select>
      <input className="mini" type="number" min={0} max={100} placeholder="weight" value={weightage} onChange={(e) => setWeightage(e.target.value)} />
      <button className="sm primary" disabled={busy} onClick={() => void add()}>Map</button>
    </div>
  );
}
