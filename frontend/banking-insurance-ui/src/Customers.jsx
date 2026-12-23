import { useCallback, useEffect, useState } from "react";
import "./Customers.css";
import "./Portal.css";
import { apiFetch } from "./api/apiClient";

const emptyCustomer = {
  customerCode: "",
  fullName: "",
  email: "",
  phone: "",
  address: "",
  isActive: true,
};



async function apiRequest(path, options = {}) {
  const response = await apiFetch(path, {
    ...options,
    headers: {
      ...(options.body
        ? { "Content-Type": "application/json" }
        : {}),
      ...options.headers,
    },
  });

  if (response.status === 403) {
    throw new Error(
      "You are not authorized to perform this action."
    );
  }

  if (!response.ok) {
    let message = `Request failed (${response.status}).`;

    try {
      const data = await response.json();
      message =
        data.detail ||
        data.title ||
        data.message ||
        message;
    } catch {
      // Keep the default message if the response is not JSON.
    }

    throw new Error(message);
  }

  if (response.status === 204) {
    return null;
  }

  const contentType = response.headers.get("content-type") || "";

  if (contentType.includes("application/json")) {
    return response.json();
  }

  return null;
}


export default function Customers() {
  const [items, setItems] = useState([]);
  const [searchInput, setSearchInput] = useState("");
  const [search, setSearch] = useState("");
  const [pageNumber, setPageNumber] = useState(1);
  const [pageSize] = useState(10);
  const [totalCount, setTotalCount] = useState(0);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState("");
  const [notice, setNotice] = useState("");
  const [modalMode, setModalMode] = useState("");
  const [selectedId, setSelectedId] = useState(null);
  const [form, setForm] = useState(emptyCustomer);
  const [saving, setSaving] = useState(false);

  const totalPages = Math.max(1, Math.ceil(totalCount / pageSize));

  const loadCustomers = useCallback(async () => {
    setLoading(true);
    setError("");

    try {
      const query = new URLSearchParams({
        search,
        pageNumber: String(pageNumber),
        pageSize: String(pageSize),
      });

      const data = await apiRequest(`/api/customers?${query}`);

      const customerItems = data?.items ?? data?.Items ?? [];
      const count = data?.totalCount ?? data?.TotalCount ?? 0;

      setItems(Array.isArray(customerItems) ? customerItems : []);
      setTotalCount(Number.isFinite(Number(count)) ? Number(count) : 0);
    } catch (err) {
      console.error("Customer list request failed:", err);
      setError(
        err instanceof TypeError
          ? "Unable to connect to the customer API. Check the API URL, backend availability, and CORS configuration."
          : err.message || "Unable to load customers."
      );
      setItems([]);
      setTotalCount(0);
    } finally {
      setLoading(false);
    }
  }, [search, pageNumber, pageSize]);

  useEffect(() => {
    loadCustomers();
  }, [loadCustomers]);

  function applySearch(event) {
    event.preventDefault();
    setPageNumber(1);
    setSearch(searchInput.trim());
    setNotice("");
  }

  function openCreate() {
    setSelectedId(null);
    setForm({ ...emptyCustomer });
    setError("");
    setNotice("");
    setModalMode("create");
  }

  async function openView(customer) {
    setError("");
    setNotice("");

    try {
      const data = await apiRequest(`/api/customers/${customer.customerId ?? customer.CustomerId}`);
      setForm(toForm(data));
      setSelectedId(data.customerId ?? data.CustomerId);
      setModalMode("view");
    } catch (err) {
      setError(err.message);
    }
  }

  async function openEdit(customer) {
    setError("");
    setNotice("");

    try {
      const id = customer.customerId ?? customer.CustomerId;
      const data = await apiRequest(`/api/customers/${id}`);
      setForm(toForm(data));
      setSelectedId(id);
      setModalMode("edit");
    } catch (err) {
      setError(err.message);
    }
  }

  function toForm(data) {
    return {
      customerCode: data.customerCode ?? data.CustomerCode ?? "",
      fullName: data.fullName ?? data.FullName ?? "",
      email: data.email ?? data.Email ?? "",
      phone: data.phone ?? data.Phone ?? "",
      address: data.address ?? data.Address ?? "",
      isActive: data.isActive ?? data.IsActive ?? true,
    };
  }

  function updateField(event) {
    const { name, value } = event.target;
    setForm((current) => ({ ...current, [name]: value }));
  }

  async function saveCustomer(event) {
    event.preventDefault();
    setSaving(true);
    setError("");
    setNotice("");

    try {
      const payload = {
        customerCode: form.customerCode.trim(),
        fullName: form.fullName.trim(),
        email: form.email.trim() || null,
        phone: form.phone.trim() || null,
        address: form.address.trim() || null,
        isActive: true,
      };

      if (modalMode === "create") {
        await apiRequest("/api/customers", {
          method: "POST",
          body: JSON.stringify(payload),
        });
        setNotice("Customer created successfully.");
      } else {
        await apiRequest(`/api/customers/${selectedId}`, {
          method: "PUT",
          body: JSON.stringify(payload),
        });
        setNotice("Customer updated successfully.");
      }

      setModalMode("");
      await loadCustomers();
    } catch (err) {
      setError(err.message || "Unable to save customer.");
    } finally {
      setSaving(false);
    }
  }

  async function deleteCustomer(customer) {
    const id = customer.customerId ?? customer.CustomerId;
    const name = customer.fullName ?? customer.FullName ?? "this customer";

    if (!window.confirm(
      `Deactivate ${name}? The record will be retained in the database.`
    )) {
      return;
    }

    setError("");
    setNotice("");

    try {
      await apiRequest(`/api/customers/${id}`, { method: "DELETE" });
      setNotice("Customer deactivated successfully.");

      if (items.length === 1 && pageNumber > 1) {
        setPageNumber((page) => page - 1);
      } else {
        await loadCustomers();
      }
    } catch (err) {
      setError(err.message || "Unable to deactivate customer.");
    }
  }

  function closeModal() {
    if (!saving) setModalMode("");
  }

  return (
    <section className="customers-page">
      <div className="customers-heading">
        <div>
          <h1>Customer Management</h1>
          <p>Manage customer records and contact details.</p>
        </div>

        <button className="customer-primary" onClick={openCreate}>
          + Add Customer
        </button>
      </div>

      {error && (
        <div className="customer-alert error" role="alert">
          {error}
        </div>
      )}

      {notice && (
        <div className="customer-alert success" role="status">
          {notice}
        </div>
      )}

      <form className="customer-search" onSubmit={applySearch}>
        <input
          value={searchInput}
          onChange={(event) => setSearchInput(event.target.value)}
          placeholder="Search customer code, name or email"
          aria-label="Search customers"
        />
        <button type="submit">Search</button>
        <button
          type="button"
          className="customer-secondary"
          onClick={() => {
            setSearchInput("");
            setSearch("");
            setPageNumber(1);
          }}
        >
          Clear
        </button>
      </form>

      <div className="customer-summary">
        <span>Total active customers: <strong>{totalCount}</strong></span>
        <span>Page {pageNumber} of {totalPages}</span>
      </div>

      <div className="table-responsive">
        <table className="customer-table">
          <thead>
            <tr>
              <th>Code</th>
              <th>Customer Name</th>
              <th>Email</th>
              <th>Phone</th>
              <th>Status</th>
              <th>Actions</th>
            </tr>
          </thead>
          <tbody>
            {loading ? (
              <tr><td colSpan="6" className="customer-empty">Loading customers...</td></tr>
            ) : items.length === 0 ? (
              <tr><td colSpan="6" className="customer-empty">No active customers found.</td></tr>
            ) : items.map((customer) => {
              const id = customer.customerId ?? customer.CustomerId;
              const code = customer.customerCode ?? customer.CustomerCode;
              const name = customer.fullName ?? customer.FullName;
              const email = customer.email ?? customer.Email;
              const phone = customer.phone ?? customer.Phone;
              const active = customer.isActive ?? customer.IsActive;

              return (
                <tr key={id}>
                  <td>{code}</td>
                  <td>{name}</td>
                  <td>{email || "—"}</td>
                  <td>{phone || "—"}</td>
                  <td>
                    <span className={`customer-status ${active ? "active" : "inactive"}`}>
                      {active ? "Active" : "Inactive"}
                    </span>
                  </td>
                  <td>
                    <div className="customer-actions">
                      <button onClick={() => openView(customer)}>View</button>
                      <button onClick={() => openEdit(customer)}>Edit</button>
                      <button
                        className="customer-danger"
                        onClick={() => deleteCustomer(customer)}
                      >
                        Deactivate
                      </button>
                    </div>
                  </td>
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>

      <div className="customer-pagination">
        <button
          disabled={loading || pageNumber <= 1}
          onClick={() => setPageNumber((page) => page - 1)}
        >
          Previous
        </button>
        <span>Page {pageNumber} of {totalPages}</span>
        <button
          disabled={loading || pageNumber >= totalPages}
          onClick={() => setPageNumber((page) => page + 1)}
        >
          Next
        </button>
      </div>

      {modalMode && (
        <div className="customer-modal-backdrop" onMouseDown={closeModal}>
          <div
            className="customer-modal"
            role="dialog"
            aria-modal="true"
            aria-labelledby="customer-modal-title"
            onMouseDown={(event) => event.stopPropagation()}
          >
            <div className="customer-modal-heading">
              <h2 id="customer-modal-title">
                {modalMode === "create" ? "Add Customer" :
                 modalMode === "edit" ? "Edit Customer" : "Customer Details"}
              </h2>
              <button
                className="customer-close"
                type="button"
                onClick={closeModal}
                aria-label="Close"
              >
                ×
              </button>
            </div>

            <form onSubmit={saveCustomer}>
              <label>
                Customer Code *
                <input
                  name="customerCode"
                  value={form.customerCode}
                  onChange={updateField}
                  maxLength={30}
                  required
                  disabled={modalMode === "view"}
                />
              </label>

              <label>
                Full Name *
                <input
                  name="fullName"
                  value={form.fullName}
                  onChange={updateField}
                  maxLength={150}
                  required
                  disabled={modalMode === "view"}
                />
              </label>

              <label>
                Email
                <input
                  type="email"
                  name="email"
                  value={form.email}
                  onChange={updateField}
                  maxLength={254}
                  disabled={modalMode === "view"}
                />
              </label>

              <label>
                Phone
                <input
                  name="phone"
                  value={form.phone}
                  onChange={updateField}
                  maxLength={10}
                  disabled={modalMode === "view"}
                />
              </label>

              <label>
                Address
                <textarea
                  name="address"
                  value={form.address}
                  onChange={updateField}
                  maxLength={500}
                  rows={3}
                  disabled={modalMode === "view"}
                />
              </label>

              {modalMode !== "view" && (
                <div className="customer-modal-actions">
                  <button
                    type="button"
                    className="customer-secondary"
                    onClick={closeModal}
                    disabled={saving}
                  >
                    Cancel
                  </button>
                  <button
                    type="submit"
                    className="customer-primary"
                    disabled={saving}
                  >
                    {saving ? "Saving..." :
                     modalMode === "create" ? "Create Customer" : "Save Changes"}
                  </button>
                </div>
              )}

              {modalMode === "view" && (
                <div className="customer-modal-actions">
                  <button
                    type="button"
                    className="customer-secondary"
                    onClick={closeModal}
                  >
                    Close
                  </button>
                </div>
              )}
            </form>
          </div>
        </div>
      )}
    </section>
  );
}