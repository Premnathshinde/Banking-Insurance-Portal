
import { useCallback, useEffect, useState } from "react";
import "./Dashboard.css";
import { apiFetch } from "./api/apiClient";
import {
  ResponsiveContainer,
  LineChart,
  Line,
  XAxis,
  YAxis,
  CartesianGrid,
  Tooltip,
  Area,
  AreaChart,
} from "recharts";
import "./Dashboard.css";

// const API_BASE = "http://127.0.0.1:5019";
// const API_BASE = import.meta.env.VITE_API_BASE_URL;


async function getJson(path) {
  debugger;
  // const response = await fetch(`${API_BASE}${path}`, {
    const response = await apiFetch(path, {
    credentials: "include",
    headers: { Accept: "application/json" },
  });

  if (response.status === 401) {
    throw new Error("Your session has expired. Please sign in again.");
  }

  if (response.status === 403) {
    throw new Error("You are not authorized to view this dashboard.");
  }

  if (!response.ok) {
    throw new Error(`Dashboard request failed: HTTP ${response.status}`);
  }

  return response.json();
}

function formatNumber(value) {
  return Number(value ?? 0).toLocaleString("en-IN");
}

function MetricCard({ title, value, subtitle, icon, color, loading }) {
  return (
    <article className="dash-metric-card">
      <div className={`dash-metric-icon ${color}`}>{icon}</div>
      <p className="dash-metric-title">{title}</p>
      <div className="dash-metric-value">
        {loading ? "Loading..." : value}
      </div>
      <p className="dash-metric-subtitle">{subtitle}</p>
    </article>
  );
}

export default function Dashboard() {
  const [summary, setSummary] = useState(null);
  const [health, setHealth] = useState(null);
  const [loading, setLoading] = useState(true);
  const [refreshing, setRefreshing] = useState(false);
  const [error, setError] = useState("");
  const [lastUpdated, setLastUpdated] = useState(null);

  const loadDashboard = useCallback(async (isInitial = false) => {
    if (isInitial) setLoading(true);
    else setRefreshing(true);

    setError("");

    try {
      const [dashboardResult, healthResult] = await Promise.all([
        getJson("/api/dashboard/summary"),
        getJson("/api/dashboard/health"),
      ]);

      setSummary(dashboardResult);
      setHealth(healthResult);
      setLastUpdated(new Date());
    } catch (err) {
      setError(err.message || "Unable to load dashboard information.");
    } finally {
      setLoading(false);
      setRefreshing(false);
    }
  }, []);

  useEffect(() => {
    loadDashboard(true);

    const timer = window.setInterval(() => {
      loadDashboard(false);
    }, 30000);

    return () => window.clearInterval(timer);
  }, [loadDashboard]);

  const trend = (summary?.customerRegistrations ?? []).map((item) => ({
    date: item.registrationDate,
    count: Number(item.customerCount  ?? 0),
  }));
// Dashboard KPI values from .NET API
const totalCustomers = summary?.totalCustomers;
  const activeCustomers = summary?.activeCustomers;
  const inactiveCustomers = summary?.inactiveCustomers;
  const createdToday = summary?.customersCreatedToday;

  return (
    <section className="dashboard-page">
      <div className="dash-welcome">
        <div>
          <span className="dash-eyebrow">BUSINESS OVERVIEW</span>
          <h2>Your banking operations at a glance</h2>
          <p>
            Business statistics and technical health from your application.
          </p>
        </div>

        <button
          type="button"
          className="dash-refresh"
          onClick={() => loadDashboard(false)}
          disabled={refreshing}
        >
          {refreshing ? "Refreshing..." : "↻ Refresh"}
        </button>
      </div>

      {error && (
        <div className="dash-alert" role="alert">
          <strong>Dashboard data unavailable</strong>
          <p>{error}</p>
          <button onClick={() => loadDashboard(false)}>Try again</button>
        </div>
      )}

      <div className="dash-section-heading">
        <div>
          <h3>Business KPIs</h3>
          <p>Live values from SQL Server</p>
        </div>
      </div>

<div className="dash-metric-grid">
  <MetricCard
    title="Total Customers"
    value={totalCustomers == null ? "—" : formatNumber(totalCustomers)}
    subtitle="All registered customer records"
    icon="♙"
    color="blue"
    loading={loading}
  />

  <MetricCard
    title="Active Customers"
    value={activeCustomers == null ? "—" : formatNumber(activeCustomers)}
    subtitle="Currently active customer records"
    icon="◉"
    color="green"
    loading={loading}
  />

  <MetricCard
    title="Inactive Customers"
    value={inactiveCustomers == null ? "—" : formatNumber(inactiveCustomers)}
    subtitle="Inactive customer records"
    icon="▣"
    color="orange"
    loading={loading}
  />

  <MetricCard
    title="New Customers Today"
    value={createdToday == null ? "—" : formatNumber(createdToday)}
    subtitle="Customers registered today"
    icon="↗"
    color="purple"
    loading={loading}
  />
</div>

      <div className="dash-chart-grid">
        <article className="dash-panel dash-trend-panel">
          <div className="dash-panel-heading">
            <div>
              <h3>Customer Growth</h3>
              <p>Customers created over the last 7 days</p>
            </div>
            <span className="dash-chart-label">7 days</span>
          </div>

          <div className="dash-chart">
            {loading ? (
              <div className="dash-chart-message">Loading trend...</div>
            ) : trend.length ? (
              <ResponsiveContainer width="100%" height="100%">
                <AreaChart data={trend} margin={{ top: 10, right: 12, left: 0, bottom: 0 }}>
                  <defs>
                    <linearGradient id="customerTrendFill" x1="0" y1="0" x2="0" y2="1">
                      <stop offset="0%" stopColor="#2563eb" stopOpacity={0.25} />
                      <stop offset="100%" stopColor="#2563eb" stopOpacity={0.02} />
                    </linearGradient>
                  </defs>
                  <CartesianGrid strokeDasharray="3 3" vertical={false} stroke="#e8edf5" />
                  <XAxis dataKey="date" tick={{ fontSize: 11 }} axisLine={false} tickLine={false} />
                  <YAxis allowDecimals={false} width={40} tick={{ fontSize: 11 }} axisLine={false} tickLine={false} />
                 <Tooltip
  contentStyle={{
    background: "#172e62",
    border: "none",
    borderRadius: "12px",
    color: "#ffffff",
    boxShadow: "0 8px 24px rgba(0,0,0,0.15)"
  }}
  labelStyle={{ color: "#dbeafe", fontWeight: 700 }}
  itemStyle={{ color: "#ffffff" }}
  formatter={(value) => [
    Number(value).toLocaleString("en-IN"),
    "New Customers"
  ]}
/>
                  <Area
                    type="monotone"
                    dataKey="count"
                    name="New customers"
                    stroke="#4f46e5"
                    strokeWidth={3}
                    fill="url(#customerTrendFill)"
                    activeDot={{ r: 7, strokeWidth: 3 }}
                  />
                </AreaChart>
              </ResponsiveContainer>
            ) : (
              <div className="dash-chart-message">
                No customer trend data available.
              </div>
            )}
          </div>
        </article>

        <article className="dash-panel dash-health-panel">
          <div className="dash-panel-heading">
            <div>
              <h3>System Health</h3>
              <p>Application and database status</p>
            </div>
            <span className="dash-live-dot" />
          </div>

          <div className="dash-health-row">
            <div className="dash-health-symbol">API</div>
            <div className="dash-health-copy">
              <strong>.NET API</strong>
              <span>Dashboard endpoint availability</span>
            </div>
            <span className={`dash-health-status ${health?.apiHealthy ? "healthy" : "unavailable"}`}>
              {health?.apiHealthy ? "Healthy" : loading ? "Checking" : "Unavailable"}
            </span>
          </div>

          <div className="dash-health-row">
            <div className="dash-health-symbol database">DB</div>
            <div className="dash-health-copy">
              <strong>SQL Server</strong>
              <span>Database connectivity check</span>
            </div>
            <span className={`dash-health-status ${health?.databaseHealthy ? "healthy" : "unavailable"}`}>
              {health?.databaseHealthy ? "Connected" : loading ? "Checking" : "Unavailable"}
            </span>
          </div>
<div className="dash-health-row">
  <div className="dash-health-symbol redis">R</div>

  <div className="dash-health-copy">
    <strong>Redis Cache</strong>
    <span>Distributed dashboard caching</span>
  </div>

  <span className={`dash-health-status ${
    health?.redisHealthy ? "healthy" : "unavailable"
  }`}>
    {health?.redisHealthy
      ? "Connected"
      : loading
        ? "Checking"
        : "Unavailable"}
  </span>
</div>
          <div className="dash-health-note">
            Prometheus metrics are available from the API's separate
            <code> /metrics</code> endpoint after monitoring is configured.
          </div>
        </article>
      </div>

      <div className="dash-panel dash-monitoring-panel">
        <div className="dash-panel-heading">
          <div>
            <h3>Technical Monitoring</h3>
            <p>Prometheus integration status</p>
          </div>
          <span className="dash-monitoring-tag">Next stage</span>
        </div>

        <div className="dash-monitoring-grid">
          <div>
            <span>Request rate</span>
            <strong>Pending integration</strong>
          </div>
          <div>
            <span>API response latency</span>
            <strong>Pending integration</strong>
          </div>
          <div>
            <span>HTTP error rate</span>
            <strong>Pending integration</strong>
          </div>
        </div>

        <p className="dash-monitoring-footnote">
          These metrics will show actual Prometheus measurements after the
          Prometheus server is installed and configured to scrape the API.
        </p>
      </div>

      <div className="dash-updated">
        {lastUpdated
          ? `Last updated ${lastUpdated.toLocaleTimeString()}`
          : "Waiting for dashboard data"}
        {" · Refreshes every 30 seconds"}
      </div>
    </section>
  );
}
