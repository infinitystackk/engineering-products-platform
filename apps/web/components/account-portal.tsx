"use client";

import { useCallback, useEffect, useState } from "react";
import WorkspaceContext from "@/components/workspace-context";

type Account = {
  userId: string;
  tenantId: string;
  email: string;
  displayName: string;
  tenantRole: string;
  isVendor: boolean;
  isVendorSuspended: boolean;
  createdAtUtc: string;
};
type Session = { user: Account; expiresAtUtc: string };
type VendorApplication = {
  id: string;
  businessName: string;
  website: string | null;
  reason: string;
  status: "pending" | "approved" | "rejected" | "changes-requested";
  createdAtUtc: string;
  decidedAtUtc: string | null;
};
type ApiError = { error?: string; title?: string; errors?: Record<string, string[]> };

async function readError(response: Response) {
  const result = await response.json().catch(() => ({})) as ApiError;
  return Object.values(result.errors ?? {}).flat()[0] || result.error || result.title || "The request could not be completed.";
}

export default function AccountPortal() {
  const [account, setAccount] = useState<Account | null>(null);
  const [vendorApplication, setVendorApplication] = useState<VendorApplication | null>(null);
  const [mode, setMode] = useState<"login" | "register">("login");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [displayName, setDisplayName] = useState("");
  const [tenantName, setTenantName] = useState("");
  const [profileName, setProfileName] = useState("");
  const [businessName, setBusinessName] = useState("");
  const [website, setWebsite] = useState("");
  const [vendorReason, setVendorReason] = useState("");
  const [workspace, setWorkspace] = useState("No project selected");
  const [environment, setEnvironment] = useState("No environment selected");
  const [theme, setTheme] = useState<"light" | "dark">("light");
  const [busy, setBusy] = useState(false);
  const [ready, setReady] = useState(false);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");

  const onWorkspaceChange = useCallback((project: string, selectedEnvironment: string) => {
    setWorkspace(project);
    setEnvironment(selectedEnvironment);
  }, []);

  const loadVendorApplication = useCallback(async () => {
    const response = await fetch("/api/identity/vendor-onboarding", { cache: "no-store" });
    if (response.status === 204) { setVendorApplication(null); return; }
    if (!response.ok) throw new Error(await readError(response));
    setVendorApplication(await response.json() as VendorApplication);
  }, []);

  const loadAccount = useCallback(async () => {
    const response = await fetch("/api/identity/me", { cache: "no-store" });
    if (response.status === 401) { setAccount(null); setVendorApplication(null); return; }
    if (!response.ok) throw new Error(await readError(response));
    const current = await response.json() as Account;
    setAccount(current);
    setProfileName(current.displayName);
    await loadVendorApplication();
  }, [loadVendorApplication]);

  useEffect(() => {
    let active = true;
    loadAccount().catch(() => { if (active) setError("The identity service is unavailable. Please try again."); })
      .finally(() => { if (active) setReady(true); });
    return () => { active = false; };
  }, [loadAccount]);

  const submitAuth = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault(); setBusy(true); setError(""); setNotice("");
    try {
      const response = await fetch(`/api/identity/${mode === "login" ? "login" : "register"}`, {
        method: "POST", headers: { "content-type": "application/json" },
        body: JSON.stringify(mode === "login" ? { email, password } : { email, password, displayName, tenantName }),
        cache: "no-store",
      });
      if (!response.ok) throw new Error(await readError(response));
      const result = await response.json() as Session;
      setAccount(result.user); setProfileName(result.user.displayName); setPassword("");
      await loadVendorApplication();
      setNotice("Your account session is active.");
      const returnTo = new URLSearchParams(window.location.search).get("returnTo");
      if (returnTo?.startsWith("/") && !returnTo.startsWith("//")) window.location.assign(returnTo);
    } catch (cause) {
      setError(cause instanceof Error ? cause.message : "The account request could not be completed.");
    } finally { setBusy(false); }
  };

  const saveProfile = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault(); setBusy(true); setError(""); setNotice("");
    try {
      const response = await fetch("/api/identity/profile", {
        method: "PUT", headers: { "content-type": "application/json" },
        body: JSON.stringify({ displayName: profileName }), cache: "no-store",
      });
      if (!response.ok) throw new Error(await readError(response));
      setAccount(await response.json() as Account);
      setNotice("Profile changes saved.");
    } catch (cause) { setError(cause instanceof Error ? cause.message : "Profile update failed."); }
    finally { setBusy(false); }
  };

  const requestVendor = async (event: React.FormEvent<HTMLFormElement>) => {
    event.preventDefault(); setBusy(true); setError(""); setNotice("");
    try {
      const response = await fetch("/api/identity/vendor-onboarding", {
        method: "POST", headers: { "content-type": "application/json" },
        body: JSON.stringify({ businessName, website: website || null, reason: vendorReason }), cache: "no-store",
      });
      if (!response.ok) throw new Error(await readError(response));
      setVendorApplication(await response.json() as VendorApplication);
      setBusinessName(""); setWebsite(""); setVendorReason("");
      setNotice("Vendor onboarding request submitted for review.");
    } catch (cause) { setError(cause instanceof Error ? cause.message : "Vendor onboarding request failed."); }
    finally { setBusy(false); }
  };

  const logout = async () => {
    setBusy(true); setError(""); setNotice("");
    try {
      const response = await fetch("/api/identity/logout", { method: "POST", cache: "no-store" });
      if (!response.ok) throw new Error(await readError(response));
      setAccount(null); setVendorApplication(null); setMode("login");
      setNotice("You have signed out.");
    } catch (cause) { setError(cause instanceof Error ? cause.message : "Sign out failed."); }
    finally { setBusy(false); }
  };

  return <main className="account-page" data-theme={theme}>
    <header className="site-header">
      <a className="brand" href="/"><span className="brand-mark">EP</span><span>Engineering Products<span className="brand-muted"> Platform</span></span></a>
      <nav aria-label="Main navigation"><a href="/">Storefront</a><a href="/products">Products</a><a href="/console">Engineering console</a><button type="button" className="account-theme" onClick={() => setTheme(value => value === "light" ? "dark" : "light")} aria-label="Toggle account theme">{theme === "light" ? "Dark mode" : "Light mode"}</button></nav>
    </header>
    <section className="account-card" aria-labelledby="account-title">
      <span className="eyebrow">SECURE PLATFORM ACCOUNT</span>
      <h1 id="account-title">{account ? `Welcome, ${account.displayName}` : mode === "login" ? "Welcome back" : "Create your account"}</h1>
      <p className="account-lede">{account ? "Manage your customer profile, workspace and vendor application from one account." : "Sign in or create an account to manage your free acquisitions, projects and publisher activity."}</p>
      {!ready ? <p role="status">Checking your account session…</p> : account ? <>
        <div className="account-summary">
          <div><span>ACCOUNT EMAIL</span><strong>{account.email}</strong></div>
          <div><span>ACCOUNT ROLE</span><strong>Customer account · {account.tenantRole}</strong></div>
          <div><span>WORKSPACE</span><strong>{workspace}</strong><small>{environment}</small></div>
        </div>
        <form className="account-form" onSubmit={saveProfile}>
          <h2>Profile settings</h2>
          <label>Display name<input required maxLength={120} value={profileName} onChange={event => setProfileName(event.target.value)} /></label>
          <button className="account-submit" disabled={busy}>{busy ? "Saving…" : "Save profile"}</button>
        </form>
        <section className="account-workspace" aria-labelledby="workspace-title">
          <h2 id="workspace-title">Your workspace</h2>
          <WorkspaceContext onContextChange={onWorkspaceChange} />
          <p>Workspace and project data are loaded from your authenticated tenant context.</p>
        </section>
        {account.isVendor && !account.isVendorSuspended && <section className="account-vendor-workspace">
          <h2>Vendor workspace</h2>
          <p>Your vendor membership is active. Manage your publisher profile, product listings, package releases and review submissions.</p>
          <a className="account-submit" href="/vendor">Open vendor workspace ↗</a>
        </section>}
        <section className="account-vendor" aria-labelledby="vendor-title">
          <h2 id="vendor-title">Vendor onboarding</h2>
          {vendorApplication ? <div className="vendor-status" role="status">
            <strong>{vendorApplication.businessName}</strong>
            <span className={`vendor-state ${vendorApplication.status}`}>{vendorApplication.status}</span>
            <p>{vendorApplication.reason}</p>
            {vendorApplication.website && <a href={vendorApplication.website} target="_blank" rel="noreferrer">{vendorApplication.website}</a>}
            <small>Submitted {new Date(vendorApplication.createdAtUtc).toLocaleString()}</small>
          </div> : <form className="account-form" onSubmit={requestVendor}>
            <p>Request vendor access while keeping your customer account. Submission does not grant vendor permissions; an authorized moderator must review it.</p>
            <label>Business or publisher name<input required maxLength={120} value={businessName} onChange={event => setBusinessName(event.target.value)} /></label>
            <label>Website (optional)<input type="url" maxLength={240} value={website} onChange={event => setWebsite(event.target.value)} placeholder="https://example.com" /></label>
            <label>Why do you want to publish here?<textarea required maxLength={600} rows={3} value={vendorReason} onChange={event => setVendorReason(event.target.value)} /></label>
            <button className="account-submit" disabled={busy}>{busy ? "Submitting…" : "Request vendor onboarding"}</button>
          </form>}
        </section>
        <button type="button" className="account-secondary" onClick={logout} disabled={busy}>Sign out</button>
      </> : <>
        <div className="account-mode" role="group" aria-label="Account action">
          <button type="button" aria-pressed={mode === "login"} onClick={() => { setMode("login"); setError(""); }}>Sign in</button>
          <button type="button" aria-pressed={mode === "register"} onClick={() => { setMode("register"); setError(""); }}>Create account</button>
        </div>
        <form className="account-form" onSubmit={submitAuth}>
          <label>Email<input type="email" autoComplete="email" required maxLength={254} value={email} onChange={event => setEmail(event.target.value)} /></label>
          {mode === "register" && <>
            <label>Your name<input autoComplete="name" required maxLength={120} value={displayName} onChange={event => setDisplayName(event.target.value)} /></label>
            <label>Workspace name<input autoComplete="organization" required maxLength={120} value={tenantName} onChange={event => setTenantName(event.target.value)} /></label>
          </>}
          <label>Password<input type="password" autoComplete={mode === "login" ? "current-password" : "new-password"} required minLength={mode === "register" ? 12 : 1} maxLength={256} value={password} onChange={event => setPassword(event.target.value)} />{mode === "register" && <small>12 or more characters with uppercase, lowercase, number and symbol.</small>}</label>
          <button className="account-submit" type="submit" disabled={busy}>{busy ? "Please wait…" : mode === "login" ? "Sign in securely" : "Create account"}</button>
        </form>
      </>}
      {error && <p className="account-error" role="alert">{error}</p>}
      {notice && <p className="account-notice" role="status">{notice}</p>}
      <p className="account-security">Session tokens are held only in an HTTP-only, same-site cookie. Registration and password login are available only in Development/Testing until a production identity provider is configured.</p>
    </section>
    <footer className="account-footer"><span>Engineering Products Platform</span><span>Secure workspace · Customer and vendor accounts</span></footer>
  </main>;
}
