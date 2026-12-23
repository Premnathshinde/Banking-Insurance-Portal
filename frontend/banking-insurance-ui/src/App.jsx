import { useCallback, useEffect, useState } from "react";
import { QRCodeSVG } from "qrcode.react";
import Dashboard from "./Dashboard.jsx";
import Customers from "./Customers.jsx";
import "./App.css";
import "./Portal.css";
import PolicyImport from "./PolicyImport";


import { apiFetch } from "./api/apiClient";
const MENU_ITEMS = [
  { label: "Dashboard", path: "/dashboard" },
  { label: "Customers", path: "/customers" },
  { label: "Policies", path: "/policies" },
  { label: "User Management", path: "/users" },
  { label: "Settings", path: "/settings" },
];

function getPageFromPath(path) {
  const item = MENU_ITEMS.find((menu) => menu.path === path);
  return item?.label ?? "Dashboard";
}

async function readResponse(response) {
  const text = await response.text();

  if (!text) return {};

  try {
    return JSON.parse(text);
  } catch {
    return { message: text };
  }
}

function getErrorMessage(data, fallback) {
  return data?.message || data?.error || data?.title || fallback;
}

function getUserFromResponse(data, fallbackUserId) {
  const source = data?.user ?? data;

  return {
    userId:
      source?.userId ??
      source?.UserId ??
      source?.username ??
      fallbackUserId,
    roleId: source?.roleId ?? source?.RoleId ?? "",
    roleName: source?.roleName ?? source?.RoleName ?? "",
    bankId: source?.bankId ?? source?.BankId ?? "",
  };
}

function getFriendlyName(user) {
  return user?.userId || user?.username || "User";
}

function SessionLoading() {
  return (
    <main className="session-loading" aria-live="polite">
      <div className="session-loading-spinner" />
      <h2>Banking &amp; Insurance Portal</h2>
      <p>Checking your session...</p>
    </main>
  );
}

function PlaceholderPage({ title }) {
  return (
    <section className="dashboard-page">
      <div className="dash-welcome">
        <div>
          <span className="dash-eyebrow">
            BANKING &amp; INSURANCE
          </span>
          <h2>{title}</h2>
          <p>This module is not connected yet.</p>
        </div>
      </div>
    </section>
  );
}

export default function App() {
  const [username, setUsername] = useState("");
  const [password, setPassword] = useState("");

  const [user, setUser] = useState(null);
  const [isAuthenticated, setIsAuthenticated] = useState(false);
  const [checkingSession, setCheckingSession] = useState(true);

  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");
  const [successMessage, setSuccessMessage] = useState("");
  const [pendingTwoFactor, setPendingTwoFactor] = useState(null);
  const [otpCode, setOtpCode] = useState("");
  const [verifyingOtp, setVerifyingOtp] = useState(false);

  const [activePage, setActivePage] = useState(
    getPageFromPath(window.location.pathname)
  );

  // All React hooks must remain inside the App component.
  const [twoFactor, setTwoFactor] = useState({
    loaded: false,
    enabled: false,
    allowMethodSelection: false,
    allowedMethods: [],
    defaultMethod: "",
  });

  const [twoFactorMethod, setTwoFactorMethod] = useState("");
  const [twoFactorConfigError, setTwoFactorConfigError] =
    useState("");

    

useEffect(() => {
  const handleSessionExpired = () => {
    setIsAuthenticated(false);
    setUser(null);

    setUsername("");
    setPassword("");

    setPendingTwoFactor(null);
    setOtpCode("");

    setError("");
    setSuccessMessage("");

    setActivePage("Dashboard");

    // Reset the current URL to the login view.
    window.history.replaceState({}, "", "/");
  };

  window.addEventListener(
    "auth:session-expired",
    handleSessionExpired
  );

  return () => {
    window.removeEventListener(
      "auth:session-expired",
      handleSessionExpired
    );
  };
}, []);

  // Load 2FA configuration from the backend.
  // When configuration cannot be retrieved, do not silently bypass it.
  useEffect(() => {
    let cancelled = false;

    async function loadTwoFactorConfig() {
      try {
        const response = await apiFetch("/api/auth/two-factor-options", {
          method: "GET",
        });

        if (!response.ok) {
          throw new Error(
            `Unable to load authentication settings (HTTP ${response.status}).`
          );
        }

        const config = await readResponse(response);

        if (cancelled) return;

        const enabled = config.enabled === true;
        const allowMethodSelection =
          config.allowMethodSelection === true;

        // Accept only methods supported by the backend.
        const allowedMethods = Array.isArray(config.allowedMethods)
          ? [
              ...new Set(
                config.allowedMethods.filter(
                  (method) =>
                    typeof method === "string" &&
                    ["Email", "Authenticator"].some(
                      (supported) =>
                        supported.toLowerCase() ===
                        method.trim().toLowerCase()
                    )
                ).map((method) =>
                  method.trim().toLowerCase() === "email"
                    ? "Email"
                    : "Authenticator"
                )
              ),
            ]
          : [];

        const configuredDefault =
          typeof config.defaultMethod === "string"
            ? config.defaultMethod.trim()
            : "";

        const defaultMethod = allowedMethods.find(
          (method) =>
            method.toLowerCase() ===
            configuredDefault.toLowerCase()
        ) || allowedMethods[0] || "";

        // Enabled 2FA requires at least one supported method.
        if (enabled && allowedMethods.length === 0) {
          throw new Error(
            "Two-factor authentication is enabled, but no valid authentication method is configured."
          );
        }

        if (
          enabled &&
          !allowMethodSelection &&
          !defaultMethod
        ) {
          throw new Error(
            "Two-factor authentication is enabled, but no default method is configured."
          );
        }

        setTwoFactor({
          loaded: true,
          enabled,
          allowMethodSelection,
          allowedMethods,
          defaultMethod,
        });

        setTwoFactorMethod(defaultMethod);
        setTwoFactorConfigError("");
      } catch (err) {
        if (!cancelled) {
          setTwoFactor({
            loaded: false,
            enabled: false,
            allowMethodSelection: false,
            allowedMethods: [],
            defaultMethod: "",
          });
          setTwoFactorConfigError(
            err instanceof TypeError
              ? "Unable to connect to the authentication API. Check the API URL, backend availability, and CORS configuration."
              : err.message || "Unable to load authentication settings."
          );
          console.error("Two-factor configuration loading failed:", err);
        }
      }
    }

    loadTwoFactorConfig();

    return () => {
      cancelled = true;
    };
  }, []);

  // Restore an existing cookie-based session after page reload.
  const restoreSession = useCallback(async () => {
    setCheckingSession(true);

    try {
      // const response = await fetch(`${API_BASE}/api/auth/me`, {
      //   method: "GET",
      //   credentials: "include",
      //   headers: {
      //     Accept: "application/json",
      //   },
      // });

      const response = await apiFetch("/api/auth/me", {
         method: "GET",
        });

      if (response.status === 401) {
        // No active session is normal when the login page first loads.
        setIsAuthenticated(false);
        setUser(null);
        return;
      }

      if (!response.ok) {
        throw new Error(`Unable to restore session (HTTP ${response.status}).`);
      }

      const data = await readResponse(response);
      const currentUser = getUserFromResponse(data, "");

      if (!currentUser.userId) {
        setIsAuthenticated(false);
        setUser(null);
        return;
      }

      setUser(currentUser);
      setIsAuthenticated(true);

      const page = getPageFromPath(window.location.pathname);
      setActivePage(page);

      if (window.location.pathname === "/") {
        window.history.replaceState({}, "", "/dashboard");
      }
    } catch (err) {
      setIsAuthenticated(false);
      setUser(null);
      console.error("Session restoration failed:", err);
    } finally {
      setCheckingSession(false);
    }
  }, []);

  useEffect(() => {
    restoreSession();
  }, [restoreSession]);

  // Support browser Back and Forward navigation.
  useEffect(() => {
    const handlePopState = () => {
      setActivePage(getPageFromPath(window.location.pathname));
    };

    window.addEventListener("popstate", handlePopState);

    return () => {
      window.removeEventListener("popstate", handlePopState);
    };
  }, []);

  const navigate = useCallback((path, label) => {
    window.history.pushState({}, "", path);
    setActivePage(label);
  }, []);

  const handleLogin = async (event) => {
    event.preventDefault();

    if (loading) return;

    if (!twoFactor.loaded || twoFactorConfigError) {
      setError(
        twoFactorConfigError ||
          "Authentication settings are still loading. Please try again."
      );
      return;
    }

    const trimmedUsername = username.trim();

    if (!trimmedUsername || !password) {
      setError("Enter your User ID and password.");
      return;
    }

    if (
      twoFactor.enabled &&
      !twoFactor.allowedMethods.some(
        (method) => method === twoFactorMethod
      ) &&
      twoFactor.allowMethodSelection
    ) {
      setError("Select a valid authentication method.");
      return;
    }

    setLoading(true);
    setError("");

    try {
      const loginRequest = {
        username: trimmedUsername,
        password,
      };

      // Preserve the existing login request when 2FA is disabled.
      // When enabled, send the configured/selected method.
      if (twoFactor.enabled) {
        loginRequest.twoFactorMethod =
          twoFactor.allowMethodSelection
            ? twoFactorMethod
            : twoFactor.defaultMethod;
      }

      // const response = await fetch(`${API_BASE}/api/auth/login`, {
      const response = await apiFetch("/api/auth/login", {
        method: "POST",
        credentials: "include",
        headers: {
          "Content-Type": "application/json",
          Accept: "application/json",
        },
        body: JSON.stringify(loginRequest),
      });

      const data = await readResponse(response);

      if (!response.ok) {
        setError(
          getErrorMessage(
            data,
            response.status === 401
              ? "Invalid credentials or additional authentication is required."
              : response.status === 403
                ? "You are not authorized to sign in."
                : response.status === 429
                  ? "Too many login attempts. Please try again later."
                  : `Login failed (HTTP ${response.status}).`
          )
        );
        return;
      }

      // Keep the user on the login screen until the second factor is verified.
      if (data?.requiresTwoFactor === true) {
        const returnedMethod = String(data.method || "").trim();
        const normalizedMethod = twoFactor.allowedMethods.find(
          (method) => method.toLowerCase() === returnedMethod.toLowerCase()
        );

        if (!data.challengeId || !normalizedMethod) {
          setError(
            "The authentication API returned an invalid verification challenge. Please sign in again."
          );
          return;
        }

        setPendingTwoFactor({
          challengeId: data.challengeId,
          method: normalizedMethod,
          requiresEnrollment: data.requiresEnrollment === true,
          provisioningUri: data.provisioningUri || "",
          manualEntryKey: data.manualEntryKey || "",
          message: data.message || "Enter your verification code to continue.",
        });

        setOtpCode("");
        setPassword("");
        setSuccessMessage(
          data.message || "Enter your verification code to continue."
        );
        setError("");
        return;
      }

      if (data?.success === false) {
        setError(getErrorMessage(data, "Unable to sign in."));
        return;
      }

      const authenticatedUser = getUserFromResponse(
        data,
        trimmedUsername
      );

      setUser(authenticatedUser);
      setIsAuthenticated(true);
      setPassword("");
      setError("");
      setActivePage("Dashboard");

      window.history.replaceState({}, "", "/dashboard");
    } catch (err)  {
  setError(
            err instanceof TypeError
              ? "Unable to connect to the authentication API. Please check the backend connection and CORS configuration."
              : err.message || "An unexpected error occurred during login."
          );
    } finally {
      setLoading(false);
    }
  };

  const handleVerifyTwoFactor = async (event) => {
    event.preventDefault();

    if (verifyingOtp || !pendingTwoFactor) return;

    if (!/^\d{6}$/.test(otpCode)) {
      setError("Enter the six-digit verification code.");
      return;
    }

    setVerifyingOtp(true);
    setError("");
    setSuccessMessage("");

    try {
      // const response = await fetch(`${API_BASE}/api/auth/verify-two-factor`, {
      const response = await apiFetch(
  "/api/auth/verify-two-factor",
  {
        method: "POST",
        credentials: "include",
        headers: {
          "Content-Type": "application/json",
          Accept: "application/json",
        },
        body: JSON.stringify({
          challengeId: pendingTwoFactor.challengeId,
          code: otpCode,
        }),
      });

      const data = await readResponse(response);

      if (!response.ok) {
        setError(
          getErrorMessage(
            data,
            response.status === 401
              ? "The verification code is invalid or expired. Please try again or sign in again."
              : response.status === 429
                ? "Too many verification attempts. Please wait and try again."
                : `Verification failed (HTTP ${response.status}).`
          )
        );
        return;
      }

      if (data?.authenticated !== true) {
        setError("The server did not confirm successful authentication.");
        return;
      }

      const authenticatedUser = getUserFromResponse(data, username.trim());
      setUser(authenticatedUser);
      setIsAuthenticated(true);
      setPendingTwoFactor(null);
      setOtpCode("");
      setPassword("");
      setError("");
      setSuccessMessage("");
      setActivePage("Dashboard");
      window.history.replaceState({}, "", "/dashboard");
    } catch (err) {
      setError(
        err instanceof TypeError
          ? "Unable to connect to the authentication API. Check the backend connection and CORS configuration."
          : err.message || "An unexpected error occurred during verification."
      );
      console.error("Two-factor verification failed:", err);
    } finally {
      setVerifyingOtp(false);
    }
  };

  const handleBackToLogin = () => {
    if (verifyingOtp) return;
    setPendingTwoFactor(null);
    setOtpCode("");
    setError("");
    setSuccessMessage("");
  };

  const handleSignOut = async () => {
    setError("");

    try {
      // const response = await fetch(`${API_BASE}/api/auth/logout`, {
      const response = await apiFetch("/api/auth/logout", {
        method: "POST",
        credentials: "include",
        headers: {
          Accept: "application/json",
        },
      });

      if (!response.ok && response.status !== 401) {
        throw new Error("The server could not complete logout.");
      }
    } catch {
      setError(
        "Could not confirm server logout. Check the API connection and try again."
      );
      return;
    }

    setIsAuthenticated(false);
    setUser(null);
    setUsername("");
    setPassword("");
    setPendingTwoFactor(null);
    setOtpCode("");
    setSuccessMessage("");
    setActivePage("Dashboard");

    window.history.replaceState({}, "", "/");
  };

  if (checkingSession) {
    return <SessionLoading />;
  }

  if (!isAuthenticated) {
    const loginDisabled =
      loading ||
      !twoFactor.loaded ||
      Boolean(twoFactorConfigError) ||
      (twoFactor.enabled &&
        twoFactor.allowedMethods.length === 0);

    return (
      <main className="login-page">
        <section className="brand-panel">
          <div className="brand-content">
            <div className="brand-logo">B</div>

            <div className="brand-caption">
              BANKING &amp; INSURANCE
            </div>

            <h1>One portal for your banking operations.</h1>

            <p className="brand-description">
              Access operational information and customer services
              through your secure business portal.
            </p>

            <p className="brand-footer">
              Secure access · Authorized users only
            </p>
          </div>
        </section>

        <section className="login-panel">
          <div className="login-card">
            <div className="mobile-logo">B</div>

            <span className="eyebrow">WELCOME BACK</span>

            <h2>Sign in to your account</h2>

            <p className="login-subtitle">
              Enter your account credentials to continue.
            </p>

            <form onSubmit={pendingTwoFactor ? handleVerifyTwoFactor : handleLogin}>
              {error && (
                <div className="error-message" role="alert">
                  {error}
                </div>
              )}

              {successMessage && (
                <div className="success-message" role="status">
                  {successMessage}
                </div>
              )}

              {!pendingTwoFactor && <>
              <label htmlFor="username">User ID</label>
              <input
                id="username"
                name="username"
                type="text"
                autoComplete="username"
                value={username}
                onChange={(event) =>
                  setUsername(event.target.value)
                }
                required
                disabled={loading}
              />

              <label htmlFor="password">Password</label>
              <input
                id="password"
                name="password"
                type="password"
                autoComplete="current-password"
                value={password}
                onChange={(event) =>
                  setPassword(event.target.value)
                }
                required
                disabled={loading}
              />

              {!twoFactor.loaded &&
                !twoFactorConfigError && (
                  <p className="two-factor-loading">
                    Loading authentication settings...
                  </p>
                )}

              {twoFactorConfigError && (
                <div className="error-message" role="alert">
                  {twoFactorConfigError}
                </div>
              )}
{twoFactor.loaded &&
  twoFactor.enabled &&
  twoFactor.allowMethodSelection && (
    <div className="login-field two-factor-field">
      <label htmlFor="twoFactorMethod">
        Authentication Type
      </label>

      <select
        id="twoFactorMethod"
        name="twoFactorMethod"
        className="two-factor-select"
        value={twoFactorMethod}
        onChange={(event) =>
          setTwoFactorMethod(event.target.value)
        }
        required
        disabled={loading}
      >
        {twoFactor.allowedMethods.map((method) => (
          <option key={method} value={method}>
            {method === "Authenticator"
              ? "Google Authenticator"
              : method}
          </option>
        ))}
      </select>

      <p className="two-factor-help">
        Choose how you want to verify your identity.
      </p>
    </div>
  )}
              </>}

              {pendingTwoFactor && (
                <div className="login-field otp-field">
                  <p className="two-factor-help">
                    {pendingTwoFactor.method === "Authenticator"
                      ? "Open Google Authenticator and enter the current six-digit code."
                      : "Enter the six-digit code sent to your registered email address."}
                  </p>

                  {/* {pendingTwoFactor.requiresEnrollment && ( */}
                  {pendingTwoFactor.requiresEnrollment &&
  pendingTwoFactor.method === "Authenticator" && (
                    <div className="enrollment-instructions">
                      <p><strong>Set up Google Authenticator</strong></p>
                      <p>Open Google Authenticator, tap <strong>+</strong>, then choose <strong>Scan a QR code</strong>.</p>
                      {pendingTwoFactor.provisioningUri && (
                        <div className="authenticator-qr-wrap" aria-label="Google Authenticator enrollment QR code">
                          <QRCodeSVG
                            value={pendingTwoFactor.provisioningUri}
                            size={220}
                            level="M"
                            includeMargin
                            title="Scan this QR code with Google Authenticator"
                          />
                          <p className="authenticator-qr-caption">
                            Scan this code in Google Authenticator. The QR is generated locally in your browser.
                          </p>
                        </div>
                      )}
                      {pendingTwoFactor.manualEntryKey && (
                        <>
                          <p>If you cannot scan the QR code, choose <strong>Enter a setup key</strong> in the app.</p>
                          <p><strong>Account:</strong> {username.trim()}</p>
                          <p className="authenticator-secret"><strong>Manual setup key:</strong> {pendingTwoFactor.manualEntryKey}</p>
                        </>
                      )}
                      {!pendingTwoFactor.provisioningUri && !pendingTwoFactor.manualEntryKey && (
                        <p className="error-message" role="alert">
                          Authenticator enrollment information is unavailable. Please go back and try again.
                        </p>
                      )}
                      <p>After adding the account, enter the current six-digit code generated by the app to finish enrollment.</p>
                    </div>
                  )}

                  <label htmlFor="otpCode">
                    {pendingTwoFactor.method === "Authenticator"
                      ? "Google Authenticator Code"
                      : "Email Verification Code"}
                  </label>
                  <input
                    id="otpCode"
                    name="otpCode"
                    type="text"
                    inputMode="numeric"
                    autoComplete="one-time-code"
                    pattern="[0-9]{6}"
                    maxLength={6}
                    placeholder="Enter 6-digit code"
                    value={otpCode}
                    onChange={(event) => setOtpCode(event.target.value.replace(/\D/g, "").slice(0, 6))}
                    required
                    disabled={verifyingOtp}
                    autoFocus
                  />
                </div>
              )}

              {/* <button type="submit" disabled={loginDisabled}>
                {loading
                  ? "Signing in..."
                  : !twoFactor.loaded
                    ? "Loading settings..."
                    : "Sign in"}
              </button> */}

              <button
                type="submit"
                disabled={pendingTwoFactor
                  ? verifyingOtp || otpCode.length !== 6
                  : loginDisabled}
              >
                {pendingTwoFactor
                  ? verifyingOtp
                    ? "Verifying code..."
                    : "Verify code"
                  : loading
                    ? "Signing in..."
                    : twoFactorConfigError
                      ? "Authentication unavailable"
                      : !twoFactor.loaded
                        ? "Loading settings..."
                        : "Sign in"}
              </button>

              {pendingTwoFactor && (
                <button
                  type="button"
                  className="otp-cancel-button"
                  onClick={handleBackToLogin}
                  disabled={verifyingOtp}
                >
                  Back to sign in
                </button>
              )}
            </form>

            <p className="security-note">
              Your access is protected by the portal's configured
              authentication policy.
            </p>

            <p className="copyright">
              © {new Date().getFullYear()} Banking &amp; Insurance Portal
            </p>
          </div>
        </section>
      </main>
    );
  }

  return (
    <div className="portal-layout">
      <aside className="portal-sidebar">
        <div className="portal-brand">
          <div className="brand-logo">B</div>
          <div>
            <strong>Banking &amp; Insurance</strong>
            <span>Business Portal</span>
          </div>
        </div>

        <nav className="portal-nav" aria-label="Main navigation">
          {MENU_ITEMS.map((item) => (
            <button
              key={item.path}
              type="button"
              className={
                activePage === item.label
                  ? "portal-nav-item selected"
                  : "portal-nav-item"
              }
              onClick={() => navigate(item.path, item.label)}
            >
              {item.label}
            </button>
          ))}
        </nav>

        <div className="portal-sidebar-bottom">
          <div className="portal-user-avatar" aria-hidden="true">
            {(user?.userId || "U").charAt(0).toUpperCase()}
          </div>

          <div className="portal-user-details">
            <strong title={user?.userId || "User"}>
              {user?.userId || "User"}
            </strong>
            <span title={user?.roleName || ""}>
              {user?.roleName || "Portal User"}
            </span>
          </div>

          <button
            type="button"
            className="portal-signout"
            onClick={handleSignOut}
            aria-label="Sign out"
            title="Sign out"
          >
            <svg
              width="17"
              height="17"
              viewBox="0 0 24 24"
              fill="none"
              stroke="currentColor"
              strokeWidth="2"
              strokeLinecap="round"
              strokeLinejoin="round"
              aria-hidden="true"
            >
              <path d="M10 17l5-5-5-5" />
              <path d="M15 12H3" />
              <path d="M12 3h6a2 2 0 0 1 2 2v14a2 2 0 0 1-2 2h-6" />
            </svg>
          </button>
        </div>
      </aside>

      <main className="portal-main">
        <header className="portal-topbar">
          <div>
            <span className="portal-topbar-label">
              BANKING &amp; INSURANCE
            </span>
            <h1>{activePage}</h1>
          </div>

          <div className="portal-topbar-user">
            <div className="portal-topbar-avatar">
              {getFriendlyName(user).charAt(0).toUpperCase()}
            </div>
            <div>
              <strong>{getFriendlyName(user)}</strong>
              <span>{user?.roleName || "Authorized User"}</span>
            </div>
          </div>
        </header>

        {error && (
          <div className="session-error" role="alert">
            {error}
          </div>
        )}

        {activePage === "Dashboard" && <Dashboard />}
        {activePage === "Customers" && <Customers />}
        {activePage === "Policies" && <PolicyImport />}
        {activePage === "User Management" && (
          <PlaceholderPage title="User Management" />
        )}
        {activePage === "Settings" && (
          <PlaceholderPage title="Settings" />
        )}
       
      </main>
    </div>
  );
}