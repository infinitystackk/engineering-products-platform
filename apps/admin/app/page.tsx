"use client";
import { FormEvent, useCallback, useEffect, useMemo, useState } from "react";
type Account = { userId: string; email: string; displayName: string; tenantRole: string };
type AdminContext = { subjectId: string; roles: string[] };
type Dashboard = { users: number; tenants: number; pendingVendorApplications: number; pendingProductListings: number; publishedProducts: number; suspendedUsers: number; apiStatus: string; databaseStatus: string; generatedAtUtc: string };
type UserRow = { id: string; tenantId: string; tenantName: string; email: string; displayName: string; tenantRole: string; isVendor: boolean; isVendorSuspended: boolean; isSuspended: boolean; createdAtUtc: string; updatedAtUtc: string };
type VendorRow = { id: string; tenantId: string; tenantName: string; applicantUserId: string; email: string; displayName: string; businessName: string; website: string | null; reason: string; status: string; isVendorSuspended: boolean; createdAtUtc: string; decidedAtUtc: string | null; decisionReason: string | null };
type AuditRow = { id: string; tenantId: string | null; actorUserId: string | null; action: string; target: string; outcome: string; createdAtUtc: string };
type ReportRow = { id: string; productId: string; slug: string; listingName: string; category: string; details: string; status: string; reporterSubjectId: string; createdAtUtc: string; resolutionNote: string | null };
type ListingRow = { productId: string; listingId: string; slug: string; name: string; vendorName: string; vendorSlug: string; category: string; summary: string; status: string; tags: string[]; supportedPlatforms: string[]; prerequisites: string[]; compatibility: string[]; evidenceUrls: string[]; requiredPermissions: string[]; thirdPartyDependencies: string[]; deliverables: string[]; exclusions: string[]; supportPolicy: string; testScope: string; requiredCosts: string; rollbackSteps: string; riskClassification: string; sellerRightsConfirmed: boolean; contentSafetyConfirmed: boolean; pricingModel: string; priceAmount: number | null; currency: string; licenseName: string; latestReleaseId: string | null; latestVersion: string | null; artifactSha256: string | null; artifactBytes: number | null; packageValidationStatus: string | null; packageValidationEvidence: string[]; securityScanStatus: string; isPublished: boolean; updatedAtUtc: string };
type OperationsSummary = { apiStatus: string; databaseStatus: string; pendingJobs: number; runningJobs: number; failedJobs: number; configuredIntegrations: number; storedArtifacts: number; backupStatus: string; generatedAtUtc: string };
type JobRow = { id: string; tenantId: string; workflowDefinitionId: string; status: string; attempts: number; error: string | null; createdAtUtc: string; startedAtUtc: string | null; completedAtUtc: string | null };
type IntegrationRow = { id: string; tenantId: string; name: string; provider: string; status: string; credentialReferencePresent: boolean; createdAtUtc: string; updatedAtUtc: string };
type Tab = "overview" | "users" | "vendors" | "listings" | "reports" | "audit" | "operations";
async function api<T>(path: string, init?: RequestInit): Promise<T> {
  const response = await fetch(path, { ...init, cache: "no-store", headers: { ...(init?.headers || {}), ...(init?.body ? { "content-type": "application/json" } : {}) } });
  if (!response.ok) { const payload = await response.json().catch(() => ({})); throw new Error(payload.title || payload.error || ("Request failed (" + response.status + ")")); }
  return response.status === 204 ? undefined as T : response.json();
}
export default function AdminHome() {
  const [account, setAccount] = useState<Account | null>(null);
  const [admin, setAdmin] = useState<AdminContext | null>(null);
  const [tab, setTab] = useState<Tab>("overview");
  const [dashboard, setDashboard] = useState<Dashboard | null>(null);
  const [users, setUsers] = useState<UserRow[]>([]);
  const [selectedUser, setSelectedUser] = useState<UserRow | null>(null);
  const [vendors, setVendors] = useState<VendorRow[]>([]);
  const [listings, setListings] = useState<ListingRow[]>([]);
  const [reports, setReports] = useState<ReportRow[]>([]);
  const [reportStatus, setReportStatus] = useState("pending");
  const [vendorStatus, setVendorStatus] = useState("pending");
  const [listingStatus, setListingStatus] = useState("pending");
  const [audit, setAudit] = useState<AuditRow[]>([]);
  const [operations, setOperations] = useState<OperationsSummary | null>(null);
  const [jobs, setJobs] = useState<JobRow[]>([]);
  const [integrations, setIntegrations] = useState<IntegrationRow[]>([]);
  const [search, setSearch] = useState("");
  const [reason, setReason] = useState("Reviewed by platform administration.");
  const [loginEmail, setLoginEmail] = useState("");
  const [loginPassword, setLoginPassword] = useState("");
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const [loading, setLoading] = useState(true);
  const roles = admin?.roles || [];
  const canUsers = roles.some(x => ["support-admin", "platform-admin", "super-admin"].includes(x));
  const canManageUsers = roles.some(x => ["platform-admin", "super-admin"].includes(x));
  const canVendors = roles.some(x => ["support-admin", "product-moderator", "platform-admin", "super-admin"].includes(x));
  const canModerate = roles.some(x => ["product-moderator", "platform-admin", "super-admin"].includes(x));
  const canReviewListings = canModerate;
  const canAudit = roles.some(x => ["support-admin", "platform-admin", "super-admin"].includes(x));
  const canOperations = roles.some(x => ["support-admin", "platform-admin", "super-admin"].includes(x));
  const visibleTabs = useMemo(() => ([
    { id: "overview" as Tab, label: "Overview", visible: true },
    { id: "users" as Tab, label: "Users & tenants", visible: canUsers },
    { id: "vendors" as Tab, label: "Vendor review", visible: canVendors },
    { id: "listings" as Tab, label: "Product review", visible: canReviewListings },
    { id: "reports" as Tab, label: "Safety reports", visible: canModerate },
    { id: "audit" as Tab, label: "Audit trail", visible: canAudit },
    { id: "operations" as Tab, label: "Operations", visible: canOperations }
  ]).filter(x => x.visible), [canUsers, canVendors, canModerate, canAudit, canOperations]);
  const loadDashboard = useCallback(async () => setDashboard(await api<Dashboard>("/api/admin/dashboard")), []);
  const loadUsers = useCallback(async () => setUsers(await api<UserRow[]>("/api/admin/users?search=" + encodeURIComponent(search) + "&limit=100")), [search]);
  const loadVendors = useCallback(async () => setVendors(await api<VendorRow[]>("/api/admin/vendors?" + (vendorStatus === "all" ? "" : "status=" + vendorStatus + "&") + "search=" + encodeURIComponent(search) + "&limit=100")), [search, vendorStatus]);
  const loadListings = useCallback(async () => setListings(await api<ListingRow[]>("/api/admin/listings?status=" + listingStatus + "&limit=100")), [listingStatus]);
  const loadReports = useCallback(async () => setReports(await api<ReportRow[]>("/api/admin/reports?status=" + reportStatus + "&limit=100")), [reportStatus]);
  const loadAudit = useCallback(async () => setAudit(await api<AuditRow[]>("/api/admin/audit?limit=100")), []);
  const loadOperations = useCallback(async () => {
    const [summary, jobRows, integrationRows] = await Promise.all([
      api<OperationsSummary>("/api/admin/operations/"),
      api<JobRow[]>("/api/admin/operations/jobs?limit=100"),
      api<IntegrationRow[]>("/api/admin/operations/integrations?limit=100")
    ]);
    setOperations(summary); setJobs(jobRows); setIntegrations(integrationRows);
  }, []);
  const enter = useCallback(async () => {
    const me = await api<Account>("/api/identity/me");
    const context = await api<AdminContext>("/api/admin/me");
    setAccount(me); setAdmin(context); await loadDashboard();
  }, [loadDashboard]);
  useEffect(() => { enter().catch(e => setError(e.message)).finally(() => setLoading(false)); }, [enter]);
  useEffect(() => {
    if (!admin) return;
    setError("");
    if (tab === "users" && canUsers) loadUsers().catch(e => setError(e.message));
    if (tab === "vendors" && canVendors) loadVendors().catch(e => setError(e.message));
    if (tab === "listings" && canReviewListings) loadListings().catch(e => setError(e.message));
    if (tab === "reports" && canModerate) loadReports().catch(e => setError(e.message));
    if (tab === "audit" && canAudit) loadAudit().catch(e => setError(e.message));
    if (tab === "operations" && canOperations) loadOperations().catch(e => setError(e.message));
  }, [admin, tab, search, canUsers, canVendors, canAudit, canReviewListings, canModerate, canOperations, loadUsers, loadVendors, loadListings, loadReports, loadAudit, loadOperations]);
  async function login(event: FormEvent) {
    event.preventDefault(); setBusy(true); setError("");
    try { await api("/api/identity/login", { method: "POST", body: JSON.stringify({ email: loginEmail, password: loginPassword }) }); await enter(); }
    catch (e) { setError(e instanceof Error ? e.message : "Sign-in failed."); } finally { setBusy(false); }
  }
  async function logout() {
    setBusy(true);
    try { await api("/api/identity/logout", { method: "POST", body: "{}" }); setAccount(null); setAdmin(null); setDashboard(null); }
    finally { setBusy(false); }
  }
  async function decideVendor(vendor: VendorRow, decision: string) {
    setBusy(true); setError("");
    try { await api("/api/admin/vendors/" + vendor.id + "/decision", { method: "POST", body: JSON.stringify({ decision, reason }) }); await loadVendors(); await loadDashboard(); }
    catch (e) { setError(e instanceof Error ? e.message : "Vendor decision failed."); } finally { setBusy(false); }
  }
  async function viewUserDetails(user: UserRow) {
    setError("");
    try { setSelectedUser(await api<UserRow>("/api/admin/users/" + user.id)); }
    catch (e) { setError(e instanceof Error ? e.message : "Unable to load account details."); }
  }
  async function decideListing(listing: ListingRow, decision: string) {
    setBusy(true); setError("");
    try { await api("/api/admin/listings/" + listing.productId + "/decision", { method: "POST", body: JSON.stringify({ decision, reason }) }); await loadListings(); await loadDashboard(); }
    catch (e) { setError(e instanceof Error ? e.message : "Product listing decision failed."); } finally { setBusy(false); }
  }

  async function setListingVisibility(listing: ListingRow, isPublished: boolean) {
    setBusy(true); setError("");
    try { await api("/api/admin/listings/" + listing.productId + "/visibility", { method: "POST", body: JSON.stringify({ isPublished, reason }) }); await loadListings(); }
    catch (e) { setError(e instanceof Error ? e.message : "Catalogue visibility update failed."); } finally { setBusy(false); }
  }

  async function revokeRelease(listing: ListingRow) {
    if (!listing.latestReleaseId) return;
    setBusy(true); setError("");
    try {
      await api("/api/admin/releases/" + listing.latestReleaseId + "/revoke", { method: "POST", body: JSON.stringify({ reason }) });
      await loadListings(); await loadDashboard();
    } catch (e) { setError(e instanceof Error ? e.message : "Release revocation failed."); }
    finally { setBusy(false); }
  }

  async function decideReport(report: ReportRow, decision: string) {
    setBusy(true); setError("");
    try {
      await api("/api/admin/reports/" + report.id + "/decision", { method: "POST", body: JSON.stringify({ decision, reason }) });
      await loadReports(); await loadListings(); await loadDashboard();
    } catch (e) { setError(e instanceof Error ? e.message : "Report decision failed."); }
    finally { setBusy(false); }
  }
  async function saveUser(user: UserRow, tenantRole: string, isSuspended: boolean) {
    setBusy(true); setError("");
    try { await api("/api/admin/users/" + user.id, { method: "PUT", body: JSON.stringify({ tenantRole, isSuspended }) }); await loadUsers(); await loadDashboard(); }
    catch (e) { setError(e instanceof Error ? e.message : "User update failed."); } finally { setBusy(false); }
  }
  if (loading) return <div className="login-wrap"><div className="notice">Checking administration session…</div></div>;
  if (!account || !admin) return <div className="login-wrap"><form className="login-card" onSubmit={login}>
    <div className="brand"><span className="brand-mark">EP</span><span>Engineering Platform<small>ADMINISTRATION</small></span></div>
    <h1>Secure sign in</h1><p>Use an account provisioned with an administrator role. Customer accounts do not receive administrative access automatically.</p>
    <label htmlFor="email">Email address</label><input id="email" type="email" autoComplete="username" required value={loginEmail} onChange={e => setLoginEmail(e.target.value)} />
    <label htmlFor="password">Password</label><input id="password" type="password" autoComplete="current-password" required value={loginPassword} onChange={e => setLoginPassword(e.target.value)} />
    {error && <div className="error" role="alert">{error}</div>}<button className="btn btn-primary" disabled={busy}>{busy ? "Signing in…" : "Sign in to Admin Portal"}</button>
    <div className="footer-note">Administrative roles are issued by the identity provider or explicit operator bootstrap configuration.</div>
  </form></div>;
  return <div className="admin-shell">
    <aside className="sidebar"><div className="brand"><span className="brand-mark">EP</span><span>Engineering Platform<small>ADMIN CONTROL PLANE</small></span></div>
      <div><p className="nav-label">WORKSPACE</p><nav className="side-nav">{visibleTabs.map(item => <button key={item.id} className={tab === item.id ? "active" : ""} onClick={() => setTab(item.id)}>{item.label}</button>)}</nav></div>
      <div className="side-bottom">ROLE SCOPED ACCESS<br />{roles.join(" · ")}<br /><br />API ENFORCEMENT ACTIVE</div>
    </aside>
    <section className="main-area"><header className="topbar"><div><small>PLATFORM OPERATIONS / ADMIN</small><strong>{tab === "overview" ? "Operations overview" : tab === "users" ? "Users & tenants" : tab === "vendors" ? "Vendor onboarding review" : tab === "listings" ? "Product listing review" : tab === "reports" ? "Marketplace safety reports" : tab === "operations" ? "Operational health & jobs" : "Audit trail"}</strong></div><div className="actor">{account.displayName} · {account.email} <button className="btn" onClick={logout} disabled={busy}>Sign out</button></div></header>
      <main className="content"><div className="page-heading"><div><span className="eyebrow">GOVERNANCE / CONTROL</span><h1>{tab === "overview" ? "Platform at a glance." : tab === "users" ? "Accounts & access." : tab === "vendors" ? "Publisher applications." : tab === "listings" ? "Catalogue submissions." : tab === "reports" ? "Safety and trust reports." : tab === "operations" ? "Operational control." : "Administrative activity."}</h1><p>Protected administration actions are authorized by the API and recorded in the audit trail.</p></div></div>
        {error && <div className="error" role="alert">{error}</div>}
        {tab === "overview" && <><div className="stats">
          <div className="stat"><span>REGISTERED USERS</span><strong>{dashboard?.users ?? "—"}</strong><small>All platform accounts</small></div>
          <div className="stat"><span>TENANTS</span><strong>{dashboard?.tenants ?? "—"}</strong><small>Registered workspaces</small></div>
          <div className="stat"><span>VENDOR REVIEWS</span><strong>{dashboard?.pendingVendorApplications ?? "—"}</strong><small>Pending moderation</small></div>
          <div className="stat"><span>PUBLISHED PRODUCTS</span><strong>{dashboard?.publishedProducts ?? "—"}</strong><small>Registry releases</small></div><div className="stat"><span>PRODUCT REVIEWS</span><strong>{dashboard?.pendingProductListings ?? "—"}</strong><small>Third-party listings pending</small></div>
        </div><section className="panel"><div className="panel-head"><div><h2>Account safety</h2><p>Suspended accounts are denied on subsequent authenticated requests.</p></div><span className="pill">{dashboard?.suspendedUsers ?? 0} suspended</span></div><p className="muted">API: {dashboard?.apiStatus || "unknown"} · Database: {dashboard?.databaseStatus || "unknown"}. Counts are queried from persisted platform records.</p></section></>}
        {tab === "users" && canUsers && <section className="panel"><div className="panel-head"><div><h2>Platform accounts</h2><p>Search by name, email or tenant. Role changes are restricted to tenant roles.</p></div></div><div className="toolbar"><input className="field" placeholder="Search users or tenants…" value={search} onChange={e => { setSearch(e.target.value); setSelectedUser(null); }} /></div>{selectedUser && <div className="notice"><strong>Account details · {selectedUser.displayName}</strong><p>{selectedUser.email} · {selectedUser.tenantName}</p><p>Account ID: {selectedUser.id}</p><p>Tenant ID: {selectedUser.tenantId}</p><p>Role: {selectedUser.tenantRole} · Status: {selectedUser.isSuspended ? "suspended" : "active"}</p><button className="btn" onClick={() => setSelectedUser(null)}>Close details</button></div>}<div className="table-wrap"><table><thead><tr><th>ACCOUNT</th><th>TENANT</th><th>ROLE</th><th>STATUS</th><th>ACTIONS</th></tr></thead><tbody>{users.map(user => <UserTableRow key={user.id} user={user} canManage={canManageUsers} busy={busy} onSave={saveUser} onDetails={viewUserDetails} />)}</tbody></table>{users.length === 0 && <div className="empty">No accounts match this search.</div>}</div></section>}
        {tab === "vendors" && canVendors && <section className="panel"><div className="panel-head"><div><h2>Vendor applications</h2><p>Only approved applicants receive the vendor role. Decisions are audited and notified.</p></div></div><div className="toolbar"><input className="field" placeholder="Search applicants or businesses…" value={search} onChange={e => setSearch(e.target.value)} /><select className="field" aria-label="Vendor application status" value={vendorStatus} onChange={e => setVendorStatus(e.target.value)}><option value="pending">Pending</option><option value="approved">Approved</option><option value="changes-requested">Changes requested</option><option value="rejected">Rejected</option><option value="all">All statuses</option></select><input className="reason" value={reason} onChange={e => setReason(e.target.value)} aria-label="Decision reason" /></div><div className="table-wrap"><table><thead><tr><th>APPLICANT</th><th>BUSINESS</th><th>APPLICATION</th><th>STATUS</th><th>DECISION</th></tr></thead><tbody>{vendors.map(vendor => <tr key={vendor.id}><td><strong>{vendor.displayName}</strong><small>{vendor.email}</small><small>{vendor.tenantName}</small></td><td><strong>{vendor.businessName}</strong><small>{vendor.website || "No website provided"}</small><small>{vendor.reason}</small></td><td><small>{new Date(vendor.createdAtUtc).toLocaleString()}</small></td><td><span className={"pill " + vendor.status}>{vendor.status}</span></td><td><div className="actions">{canModerate && vendor.status === "pending" && <><button className="btn btn-primary" disabled={busy} onClick={() => decideVendor(vendor, "approved")}>Approve</button><button className="btn" disabled={busy} onClick={() => decideVendor(vendor, "changes-requested")}>Request changes</button><button className="btn btn-danger" disabled={busy} onClick={() => decideVendor(vendor, "rejected")}>Reject</button></>}{canModerate && vendor.status === "approved" && !vendor.isVendorSuspended && <button className="btn btn-danger" disabled={busy} onClick={() => decideVendor(vendor, "suspended")}>Suspend vendor</button>}{canModerate && vendor.status === "approved" && vendor.isVendorSuspended && <button className="btn btn-primary" disabled={busy} onClick={() => decideVendor(vendor, "reactivated")}>Reactivate vendor</button>}</div></td></tr>)}</tbody></table>{vendors.length === 0 && <div className="empty">No vendor applications match this filter.</div>}</div></section>}
        {tab === "listings" && canReviewListings && <section className="panel"><div className="panel-head"><div><h2>Third-party product submissions</h2><p>Only listings with an approved vendor, published technical release and moderator decision become public.</p></div></div><div className="toolbar"><select className="field" aria-label="Product listing status" value={listingStatus} onChange={e => setListingStatus(e.target.value)}><option value="pending">Pending review</option><option value="approved">Approved</option><option value="rejected">Rejected</option><option value="changes-requested">Changes requested</option><option value="all">All statuses</option></select><span className="pill">{listings.length} listings</span><input className="reason" value={reason} onChange={e => setReason(e.target.value)} aria-label="Product listing decision reason" /></div><div className="table-wrap"><table><thead><tr><th>PRODUCT</th><th>VENDOR</th><th>METADATA</th><th>RELEASE</th><th>VISIBILITY</th><th>DECISION / ACTIONS</th></tr></thead><tbody>{listings.map(listing => <tr key={listing.productId}><td><strong>{listing.name}</strong><small>{listing.slug}</small><small>{listing.summary}</small></td><td><strong>{listing.vendorName}</strong><small>{listing.vendorSlug}</small></td><td><small>{listing.category} · {listing.tags.join(", ")}</small><small>Platforms: {listing.supportedPlatforms.join(", ")}</small><small>Prerequisites: {listing.prerequisites.join(", ")}</small><small>Compatibility: {listing.compatibility.join(", ")}</small><small>Permissions: {listing.requiredPermissions.join(", ")}</small><small>Third-party dependencies: {listing.thirdPartyDependencies.join(", ")}</small><small>Deliverables: {listing.deliverables.join(", ")}</small><small>Exclusions: {listing.exclusions.join(", ")}</small><small>Evidence: {listing.evidenceUrls.map((url, index) => <a key={url} href={url} target="_blank" rel="noreferrer">Evidence {index + 1} · </a>)}</small><small>Test scope: {listing.testScope}</small><small>Costs: {listing.requiredCosts}</small><small>Rollback: {listing.rollbackSteps}</small><small>Risk classification: {listing.riskClassification}</small><small>Support: {listing.supportPolicy}</small><small>Package validation: {listing.packageValidationStatus || "No published release"} · Security scan: {listing.securityScanStatus}</small><small>SHA-256: {listing.artifactSha256 || "—"} · Bytes: {listing.artifactBytes ?? "—"}</small><small>Package evidence: {listing.packageValidationEvidence.join(", ") || "No validation errors recorded"}</small><small>Seller rights attested: {listing.sellerRightsConfirmed ? "Yes" : "No"}</small><small>Content safety attested: {listing.contentSafetyConfirmed ? "Yes" : "No"}</small><small>{listing.pricingModel} · free-only · {listing.licenseName}</small></td><td>{listing.latestVersion ? "v" + listing.latestVersion : "No published release"}</td><td><span className={"pill " + (listing.isPublished ? "approved" : "pending")}>{listing.isPublished ? "public" : "hidden"}</span></td><td><div className="actions">{listing.status === "pending" && <><button className="btn btn-primary" disabled={busy || !listing.latestVersion} onClick={() => decideListing(listing, "approved")}>Approve</button><button className="btn" disabled={busy} onClick={() => decideListing(listing, "changes-requested")}>Request changes</button><button className="btn btn-danger" disabled={busy} onClick={() => decideListing(listing, "rejected")}>Reject</button></>}{listing.status === "approved" && listing.isPublished && <button className="btn btn-danger" disabled={busy} onClick={() => setListingVisibility(listing, false)}>Disable listing</button>}{listing.status === "approved" && listing.isPublished && listing.latestReleaseId && <button className="btn btn-danger" disabled={busy} onClick={() => revokeRelease(listing)}>Revoke latest release</button>}{listing.status === "approved" && !listing.isPublished && <button className="btn btn-primary" disabled={busy} onClick={() => setListingVisibility(listing, true)}>Restore visibility</button>}</div></td></tr>)}</tbody></table>{listings.length === 0 && <div className="empty">No product listings are awaiting moderation.</div>}</div></section>}
        {tab === "reports" && canModerate && <section className="panel"><div className="panel-head"><div><h2>Marketplace safety reports</h2><p>Review buyer reports. Suspending a listing immediately removes it from public catalogue and blocks acquisition and downloads.</p></div></div><div className="toolbar"><select className="field" aria-label="Report status" value={reportStatus} onChange={e => setReportStatus(e.target.value)}><option value="pending">Pending</option><option value="resolved">Resolved</option><option value="dismissed">Dismissed</option></select><input className="reason" value={reason} onChange={e => setReason(e.target.value)} aria-label="Report decision reason" /></div><div className="table-wrap"><table><thead><tr><th>LISTING</th><th>REPORT</th><th>REPORTER</th><th>RECEIVED</th><th>STATUS / ACTION</th></tr></thead><tbody>{reports.map(report => <tr key={report.id}><td><strong>{report.listingName}</strong><small>{report.slug}</small><small>{report.productId}</small></td><td><span className="pill">{report.category}</span><small>{report.details}</small></td><td><small>{report.reporterSubjectId}</small></td><td><small>{new Date(report.createdAtUtc).toLocaleString()}</small></td><td><span className={"pill " + report.status}>{report.status}</span>{report.resolutionNote && <small>{report.resolutionNote}</small>}{report.status === "pending" && <div className="actions"><button className="btn btn-primary" disabled={busy} onClick={() => decideReport(report, "resolved")}>Resolve</button><button className="btn" disabled={busy} onClick={() => decideReport(report, "dismissed")}>Dismiss</button><button className="btn btn-danger" disabled={busy} onClick={() => decideReport(report, "suspend-listing")}>Suspend listing</button></div>}</td></tr>)}</tbody></table>{reports.length === 0 && <div className="empty">No reports match this status.</div>}</div></section>}
        {tab === "operations" && canOperations && <><div className="stats">
          <div className="stat"><span>DATABASE</span><strong>{operations?.databaseStatus || "—"}</strong><small>Live connection probe</small></div>
          <div className="stat"><span>PENDING JOBS</span><strong>{operations?.pendingJobs ?? "—"}</strong><small>Persisted queue records</small></div>
          <div className="stat"><span>RUNNING / FAILED</span><strong>{operations ? operations.runningJobs + " / " + operations.failedJobs : "—"}</strong><small>Worker state counts</small></div>
          <div className="stat"><span>INTEGRATIONS</span><strong>{operations?.configuredIntegrations ?? "—"}</strong><small>Tenant connection metadata</small></div>
          <div className="stat"><span>BACKUP STATUS</span><strong>{operations?.backupStatus || "unknown"}</strong><small>No backup provider status is wired yet</small></div>
        </div><section className="panel"><div className="panel-head"><div><h2>Worker jobs</h2><p>Cross-tenant operational visibility. Job controls are not enabled while execution uses a single-instance in-process queue.</p></div></div><div className="table-wrap"><table><thead><tr><th>JOB</th><th>TENANT</th><th>STATUS</th><th>ATTEMPTS</th><th>CREATED</th><th>ERROR</th></tr></thead><tbody>{jobs.map(job => <tr key={job.id}><td>{job.id}</td><td>{job.tenantId}</td><td><span className="pill">{job.status}</span></td><td>{job.attempts}</td><td>{new Date(job.createdAtUtc).toLocaleString()}</td><td>{job.error || "—"}</td></tr>)}</tbody></table>{jobs.length === 0 && <div className="empty">No persisted jobs found.</div>}</div></section><section className="panel"><div className="panel-head"><div><h2>Integration registry</h2><p>Metadata only. Secret values and integration configuration are never exposed in this view.</p></div></div><div className="table-wrap"><table><thead><tr><th>INTEGRATION</th><th>PROVIDER</th><th>TENANT</th><th>STATUS</th><th>CREDENTIAL REFERENCE</th></tr></thead><tbody>{integrations.map(item => <tr key={item.id}><td>{item.name}</td><td>{item.provider}</td><td>{item.tenantId}</td><td><span className="pill">{item.status}</span></td><td>{item.credentialReferencePresent ? "Configured" : "Missing"}</td></tr>)}</tbody></table>{integrations.length === 0 && <div className="empty">No integrations configured.</div>}</div></section><div className="notice">Storage inventory: {operations?.storedArtifacts ?? 0} artifact records. Backup verification is not integrated; status is intentionally reported as unknown.</div></>}
        {tab === "audit" && canAudit && <section className="panel"><div className="panel-head"><div><h2>Recent privileged activity</h2><p>Cross-tenant administration events, actor and target references.</p></div></div><div className="table-wrap"><table><thead><tr><th>WHEN</th><th>ACTION</th><th>TENANT</th><th>ACTOR</th><th>TARGET</th><th>OUTCOME</th></tr></thead><tbody>{audit.map(row => <tr key={row.id}><td>{new Date(row.createdAtUtc).toLocaleString()}</td><td><strong>{row.action}</strong></td><td>{row.tenantId || "Platform"}</td><td>{row.actorUserId || "System"}</td><td>{row.target}</td><td><span className="pill">{row.outcome}</span></td></tr>)}</tbody></table>{audit.length === 0 && <div className="empty">No audit events are available.</div>}</div></section>}
        <div className="footer-note">Session role context is informational; every administrative operation is independently authorized by the API.</div>
      </main>
    </section>
  </div>;
}
function UserTableRow({ user, canManage, busy, onSave, onDetails }: { user: UserRow; canManage: boolean; busy: boolean; onSave: (user: UserRow, role: string, suspended: boolean) => void; onDetails: (user: UserRow) => void }) {
  const [role, setRole] = useState(user.tenantRole);
  const [suspended, setSuspended] = useState(user.isSuspended);
  useEffect(() => { setRole(user.tenantRole); setSuspended(user.isSuspended); }, [user.tenantRole, user.isSuspended]);
  return <tr><td><strong>{user.displayName}</strong><small>{user.email}</small></td><td>{user.tenantName}</td><td>{canManage ? <select className="field" value={role} onChange={e => setRole(e.target.value)}><option value="tenant-admin">Tenant admin</option><option value="product-publisher">Product publisher</option></select> : <span className="pill">{user.tenantRole}</span>}{user.isVendor && <span className={"pill " + (user.isVendorSuspended ? "suspended" : "active")}>{user.isVendorSuspended ? "vendor suspended" : "vendor"}</span>}</td><td><span className={"pill " + (suspended ? "suspended" : "active")}>{suspended ? "suspended" : "active"}</span>{canManage && <label><input type="checkbox" checked={suspended} onChange={e => setSuspended(e.target.checked)} /> Suspend</label>}</td><td><div className="actions"><button className="btn" onClick={() => onDetails(user)}>Details</button>{canManage && <button className="btn btn-primary" disabled={busy || (role === user.tenantRole && suspended === user.isSuspended)} onClick={() => onSave(user, role, suspended)}>Save</button>}</div></td></tr>;
}
