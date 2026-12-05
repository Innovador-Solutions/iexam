import { useCallback, useEffect, useState } from "react";
import { ApiException, api } from "../api/client";
import type { CampusDto, InstitutionDto, VenueRow } from "../api/types";
import { useSession } from "../auth/SessionContext";
import { P } from "../auth/permissions";

type Sub = "institutions" | "campuses" | "venues";

export function OrganizationScreen() {
  const { can } = useSession();
  const subs: { key: Sub; label: string }[] = [
    { key: "institutions", label: "Institutions" },
    { key: "campuses", label: "Campuses" },
    { key: "venues", label: "Venues" },
  ];
  const [sub, setSub] = useState<Sub>("institutions");

  return (
    <div className="screen">
      <header className="screen-head"><h1>Organization</h1></header>
      <div className="tabs">
        {subs.map((s) => (
          <button key={s.key} className={`tab ${sub === s.key ? "active" : ""}`} onClick={() => setSub(s.key)}>
            {s.label}
          </button>
        ))}
      </div>
      {sub === "institutions" && <Institutions canManage={can(P.InstitutionsManage)} />}
      {sub === "campuses" && <Campuses canManage={can(P.CampusesManage)} />}
      {sub === "venues" && <Venues canManage={can(P.VenuesManage)} />}
    </div>
  );
}

// ---------------- Institutions ----------------
function Institutions({ canManage }: { canManage: boolean }) {
  const [rows, setRows] = useState<InstitutionDto[] | null>(null);
  const [total, setTotal] = useState(0);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [showCreate, setShowCreate] = useState(false);

  const load = useCallback(async () => {
    setError(null);
    try {
      const res = await api.institutions(1, 100);
      setRows(res.items);
      setTotal(res.total);
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not load institutions.");
    }
  }, []);

  useEffect(() => { void load(); }, [load]);

  return (
    <div className="panel" style={{ marginTop: 14 }}>
      <div className="sittings-head">
        <h3 style={{ marginTop: 0 }}>Institutions {rows && <span className="muted small">({total})</span>}</h3>
        {canManage && <button className="sm primary" onClick={() => setShowCreate(true)}>Add institution</button>}
      </div>
      {error && <p className="error">{error}</p>}
      {notice && <p className="notice">{notice}</p>}
      {rows === null ? (
        <p className="muted">Loading…</p>
      ) : rows.length === 0 ? (
        <p className="muted">No institutions yet.</p>
      ) : (
        <div className="table-wrap">
          <table className="table compact">
            <thead><tr><th>Code</th><th>Name</th><th>Status</th></tr></thead>
            <tbody>
              {rows.map((r) => (
                <tr key={r.publicId}>
                  <td className="strong nowrap">{r.code}</td>
                  <td>{r.name}</td>
                  <td><StatusBadge status={r.status} /></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {showCreate && (
        <CreateInstitution
          onClose={() => setShowCreate(false)}
          onDone={(msg) => { setShowCreate(false); setNotice(msg); void load(); }}
        />
      )}
    </div>
  );
}

function CreateInstitution({ onClose, onDone }: { onClose: () => void; onDone: (msg: string) => void }) {
  const [code, setCode] = useState("");
  const [name, setName] = useState("");
  const [contactEmail, setContactEmail] = useState("");
  const [contactPhone, setContactPhone] = useState("");
  const [address, setAddress] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  async function submit() {
    if (!code.trim() || !name.trim()) { setError("Code and name are required."); return; }
    setBusy(true); setError(null);
    try {
      await api.createInstitution({
        code: code.trim(),
        name: name.trim(),
        contactEmail: contactEmail.trim() || undefined,
        contactPhone: contactPhone.trim() || undefined,
        address: address.trim() || undefined,
      });
      onDone(`Institution ${code.trim()} created.`);
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Create failed.");
      setBusy(false);
    }
  }

  return (
    <div className="modal-backdrop" role="dialog" aria-modal="true">
      <div className="modal card">
        <h2>Add institution</h2>
        {error && <p className="error">{error}</p>}
        <label className="block"><span>Code</span>
          <input value={code} onChange={(e) => setCode(e.target.value)} placeholder="e.g. INST-001" /></label>
        <label className="block"><span>Name</span>
          <input value={name} onChange={(e) => setName(e.target.value)} /></label>
        <label className="block"><span>Contact email</span>
          <input value={contactEmail} onChange={(e) => setContactEmail(e.target.value)} type="email" /></label>
        <label className="block"><span>Contact phone</span>
          <input value={contactPhone} onChange={(e) => setContactPhone(e.target.value)} /></label>
        <label className="block"><span>Address</span>
          <textarea value={address} onChange={(e) => setAddress(e.target.value)} rows={2} /></label>
        <div className="modal-actions">
          <button onClick={onClose}>Cancel</button>
          <button className="primary" disabled={busy} onClick={() => void submit()}>{busy ? "Creating…" : "Create"}</button>
        </div>
      </div>
    </div>
  );
}

// ---------------- Campuses ----------------
function Campuses({ canManage }: { canManage: boolean }) {
  const [rows, setRows] = useState<CampusDto[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [showCreate, setShowCreate] = useState(false);

  const load = useCallback(async () => {
    setError(null);
    try {
      setRows(await api.campuses());
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not load campuses.");
    }
  }, []);

  useEffect(() => { void load(); }, [load]);

  return (
    <div className="panel" style={{ marginTop: 14 }}>
      <div className="sittings-head">
        <h3 style={{ marginTop: 0 }}>Campuses</h3>
        {canManage && <button className="sm primary" onClick={() => setShowCreate(true)}>Add campus</button>}
      </div>
      {error && <p className="error">{error}</p>}
      {notice && <p className="notice">{notice}</p>}
      {rows === null ? (
        <p className="muted">Loading…</p>
      ) : rows.length === 0 ? (
        <p className="muted">No campuses yet.</p>
      ) : (
        <div className="table-wrap">
          <table className="table compact">
            <thead><tr><th>Code</th><th>Name</th><th>Status</th></tr></thead>
            <tbody>
              {rows.map((r) => (
                <tr key={r.publicId}>
                  <td className="strong nowrap">{r.code}</td>
                  <td>{r.name}</td>
                  <td><StatusBadge status={r.status} /></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {showCreate && (
        <CreateCampus
          onClose={() => setShowCreate(false)}
          onDone={(msg) => { setShowCreate(false); setNotice(msg); void load(); }}
        />
      )}
    </div>
  );
}

function CreateCampus({ onClose, onDone }: { onClose: () => void; onDone: (msg: string) => void }) {
  const [institutions, setInstitutions] = useState<InstitutionDto[]>([]);
  const [institutionPublicId, setInstitutionPublicId] = useState("");
  const [code, setCode] = useState("");
  const [name, setName] = useState("");
  const [address, setAddress] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    api.institutions(1, 100).then((r) => setInstitutions(r.items)).catch((e) =>
      setError(e instanceof ApiException ? e.message : "Could not load institutions."));
  }, []);

  async function submit() {
    if (!institutionPublicId) { setError("Select an institution."); return; }
    if (!code.trim() || !name.trim()) { setError("Code and name are required."); return; }
    setBusy(true); setError(null);
    try {
      await api.createCampus({
        institutionPublicId,
        code: code.trim(),
        name: name.trim(),
        address: address.trim() || undefined,
      });
      onDone(`Campus ${code.trim()} created.`);
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Create failed.");
      setBusy(false);
    }
  }

  return (
    <div className="modal-backdrop" role="dialog" aria-modal="true">
      <div className="modal card">
        <h2>Add campus</h2>
        {error && <p className="error">{error}</p>}
        <label className="block"><span>Institution</span>
          <select value={institutionPublicId} onChange={(e) => setInstitutionPublicId(e.target.value)}>
            <option value="">Select…</option>
            {institutions.map((i) => <option key={i.publicId} value={i.publicId}>{i.code} — {i.name}</option>)}
          </select>
        </label>
        <label className="block"><span>Code</span>
          <input value={code} onChange={(e) => setCode(e.target.value)} placeholder="e.g. CMP-001" /></label>
        <label className="block"><span>Name</span>
          <input value={name} onChange={(e) => setName(e.target.value)} /></label>
        <label className="block"><span>Address</span>
          <textarea value={address} onChange={(e) => setAddress(e.target.value)} rows={2} /></label>
        <div className="modal-actions">
          <button onClick={onClose}>Cancel</button>
          <button className="primary" disabled={busy} onClick={() => void submit()}>{busy ? "Creating…" : "Create"}</button>
        </div>
      </div>
    </div>
  );
}

// ---------------- Venues ----------------
function Venues({ canManage }: { canManage: boolean }) {
  const [rows, setRows] = useState<VenueRow[] | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [notice, setNotice] = useState<string | null>(null);
  const [showCreate, setShowCreate] = useState(false);

  const load = useCallback(async () => {
    setError(null);
    try {
      setRows(await api.venues());
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Could not load venues.");
    }
  }, []);

  useEffect(() => { void load(); }, [load]);

  return (
    <div className="panel" style={{ marginTop: 14 }}>
      <div className="sittings-head">
        <h3 style={{ marginTop: 0 }}>Venues</h3>
        {canManage && <button className="sm primary" onClick={() => setShowCreate(true)}>Add venue</button>}
      </div>
      {error && <p className="error">{error}</p>}
      {notice && <p className="notice">{notice}</p>}
      {rows === null ? (
        <p className="muted">Loading…</p>
      ) : rows.length === 0 ? (
        <p className="muted">No venues yet.</p>
      ) : (
        <div className="table-wrap">
          <table className="table compact">
            <thead><tr><th>Code</th><th>Name</th><th className="num">Capacity</th><th>Status</th></tr></thead>
            <tbody>
              {rows.map((r) => (
                <tr key={r.publicId}>
                  <td className="strong nowrap">{r.code}</td>
                  <td>{r.name}</td>
                  <td className="num">{r.capacity ?? "—"}</td>
                  <td><StatusBadge status={r.status} /></td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      )}
      {showCreate && (
        <CreateVenue
          onClose={() => setShowCreate(false)}
          onDone={(msg) => { setShowCreate(false); setNotice(msg); void load(); }}
        />
      )}
    </div>
  );
}

function CreateVenue({ onClose, onDone }: { onClose: () => void; onDone: (msg: string) => void }) {
  const [campuses, setCampuses] = useState<CampusDto[]>([]);
  const [campusPublicId, setCampusPublicId] = useState("");
  const [code, setCode] = useState("");
  const [name, setName] = useState("");
  const [capacity, setCapacity] = useState("");
  const [address, setAddress] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    api.campuses().then(setCampuses).catch(() => { /* campus link is optional */ });
  }, []);

  async function submit() {
    if (!code.trim() || !name.trim()) { setError("Code and name are required."); return; }
    const cap = capacity.trim() ? Number(capacity) : undefined;
    if (cap !== undefined && (!Number.isFinite(cap) || cap < 0)) { setError("Capacity must be a non-negative number."); return; }
    setBusy(true); setError(null);
    try {
      await api.createVenue({
        code: code.trim(),
        name: name.trim(),
        campusPublicId: campusPublicId || undefined,
        capacity: cap,
        address: address.trim() || undefined,
      });
      onDone(`Venue ${code.trim()} created.`);
    } catch (e) {
      setError(e instanceof ApiException ? e.message : "Create failed.");
      setBusy(false);
    }
  }

  return (
    <div className="modal-backdrop" role="dialog" aria-modal="true">
      <div className="modal card">
        <h2>Add venue</h2>
        {error && <p className="error">{error}</p>}
        <label className="block"><span>Code</span>
          <input value={code} onChange={(e) => setCode(e.target.value)} placeholder="e.g. VEN-001" /></label>
        <label className="block"><span>Name</span>
          <input value={name} onChange={(e) => setName(e.target.value)} /></label>
        <label className="block"><span>Campus (optional)</span>
          <select value={campusPublicId} onChange={(e) => setCampusPublicId(e.target.value)}>
            <option value="">None</option>
            {campuses.map((c) => <option key={c.publicId} value={c.publicId}>{c.code} — {c.name}</option>)}
          </select>
        </label>
        <label className="block"><span>Capacity (optional)</span>
          <input value={capacity} onChange={(e) => setCapacity(e.target.value)} type="number" min={0} /></label>
        <label className="block"><span>Address</span>
          <textarea value={address} onChange={(e) => setAddress(e.target.value)} rows={2} /></label>
        <div className="modal-actions">
          <button onClick={onClose}>Cancel</button>
          <button className="primary" disabled={busy} onClick={() => void submit()}>{busy ? "Creating…" : "Create"}</button>
        </div>
      </div>
    </div>
  );
}

function StatusBadge({ status }: { status: string }) {
  const tone = status === "Active" ? "ok" : status === "Suspended" || status === "Inactive" ? "bad" : "";
  return <span className={`badge ${tone ? `badge-${tone}` : ""}`}>{status}</span>;
}
