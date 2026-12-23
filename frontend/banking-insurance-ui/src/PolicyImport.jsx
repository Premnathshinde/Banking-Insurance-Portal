
import React, { useCallback, useEffect, useState } from "react";
import "./PolicyImport.css";
import { apiFetch } from "./api/apiClient";

// const API_BASE = import.meta.env.VITE_API_BASE_URL;

const PAGE_SIZE = 10;

const EMPTY_POLICY = {
    policyNumber: "",
    customerCode: "",
    customerName: "",
    insuranceCompany: "",
    policyType: "",
    policyStartDate: "",
    policyEndDate: "",
    premiumAmount: "",
    sumInsured: "",
    policyStatus: ""
};

const SUPPORTED_EXTENSIONS = [
    ".pdf",
    ".jpg",
    ".jpeg",
    ".png",
    ".tif",
    ".tiff",
    ".xlsx",
    ".xlsm"
];

function getErrorMessage(data, fallback) {
    return data?.message || data?.title || fallback;
}

function formatDate(value) {
    if (!value) return "-";

    const date = new Date(value);

    if (Number.isNaN(date.getTime())) return "-";

    return date.toLocaleDateString("en-IN");
}

function getDateInputValue(value) {
    if (!value) return "";

    return String(value).substring(0, 10);
}

function formatAmount(value) {
    if (value === null || value === undefined || value === "") {
        return "-";
    }

    return Number(value).toLocaleString("en-IN", {
        minimumFractionDigits: 2,
        maximumFractionDigits: 2
    });
}

function isValidStatus(value) {
    return String(value || "").toLowerCase() === "valid";
}

export default function PolicyImport() {
    // Upload state
    const [files, setFiles] = useState([]);
    const [uploading, setUploading] = useState(false);

    // Batch state
    const [batches, setBatches] = useState([]);
    const [batchPage, setBatchPage] = useState(1);
    const [batchTotal, setBatchTotal] = useState(0);
    const [loadingBatches, setLoadingBatches] = useState(false);

    // Selected batch
    const [selectedBatch, setSelectedBatch] = useState(null);

    // Staging state
    const [stagingRecords, setStagingRecords] = useState([]);
    const [stagingPage, setStagingPage] = useState(1);
    const [stagingTotal, setStagingTotal] = useState(0);
    const [loadingStaging, setLoadingStaging] = useState(false);

    // Edit state
    const [editingRecord, setEditingRecord] = useState(null);
    const [editForm, setEditForm] = useState(EMPTY_POLICY);
    const [saving, setSaving] = useState(false);

    // Submit state
    const [submitting, setSubmitting] = useState(false);

    // General messages
    const [message, setMessage] = useState("");
    const [error, setError] = useState("");

    // Used to refresh batch listing.
    const [refreshKey, setRefreshKey] = useState(0);

    // --------------------------------------------------
    // COMMON API REQUEST
    // --------------------------------------------------

    const apiRequest = useCallback(async (url, options = {}) => {

           const headers = {
        Accept: "application/json",
        ...(options.headers || {})
    };

    // Add JSON content type only for JSON requests.
    // FormData must not have a manually assigned content type.
    if (
        options.body &&
        !(options.body instanceof FormData) &&
        !headers["Content-Type"]
    ) {
        headers["Content-Type"] = "application/json";
    }
    
        const response = await apiFetch(url, {
        // const response = await fetch(`${API_BASE}${url}`, {
            ...options,
            credentials: "include"
        });

        let data = {};

        try {
            data = await response.json();
        } catch {
            data = {};
        }

        if (response.status === 401) {
            throw new Error(
                "Your session has expired or you are not authenticated. Please log in again."
            );
        }

        if (response.status === 403) {
            throw new Error(
                "You do not have permission to perform this operation."
            );
        }

        if (!response.ok) {
            throw new Error(
                getErrorMessage(data, "Something went wrong.")
            );
        }

        if (data.success === false) {
            throw new Error(
                getErrorMessage(data, "Request failed.")
            );
        }

        return data;
    }, []);

    // --------------------------------------------------
    // LOAD BATCHES
    // --------------------------------------------------

    const loadBatches = useCallback(async () => {
        setLoadingBatches(true);

        try {
            const result = await apiRequest(
                `/api/policy-review/batches?pageNumber=${batchPage}&pageSize=${PAGE_SIZE}`
            );

            const data = result.data || {};
            const records = data.records || [];

            setBatches(records);
            setBatchTotal(data.totalRecords || 0);

            // Keep selected batch summary updated from database.
            setSelectedBatch(current => {
                if (!current) return current;

                const updatedBatch = records.find(
                    item => item.batchId === current.batchId
                );

                return updatedBatch
                    ? { ...current, ...updatedBatch }
                    : current;
            });

            return records;
        } catch (err) {
            setError(err.message);
            return [];
        } finally {
            setLoadingBatches(false);
        }
    }, [apiRequest, batchPage]);

    useEffect(() => {
        loadBatches();
    }, [loadBatches, refreshKey]);

    // --------------------------------------------------
    // LOAD STAGING RECORDS
    // --------------------------------------------------

    const loadStaging = useCallback(async (
        batchId,
        pageNumber = 1
    ) => {
        if (!batchId) return;

        setLoadingStaging(true);

        try {
            const result = await apiRequest(
                `/api/policy-review/batches/${batchId}/staging?pageNumber=${pageNumber}&pageSize=${PAGE_SIZE}`
            );

            const data = result.data || {};

            setStagingRecords(data.records || []);
            setStagingTotal(data.totalRecords || 0);
            setStagingPage(data.pageNumber || pageNumber);

            setSelectedBatch(current => ({
                ...(current || {}),
                batchId: data.batchId,
                batchReference: data.batchReference,
                batchStatus: data.batchStatus
            }));

            return data;
        } catch (err) {
            setError(err.message);
            return null;
        } finally {
            setLoadingStaging(false);
        }
    }, [apiRequest]);

    // --------------------------------------------------
    // REFRESH SELECTED BATCH
    // --------------------------------------------------

    const refreshSelectedBatch = async () => {
        if (!selectedBatch?.batchId) return;

        await loadStaging(
            selectedBatch.batchId,
            stagingPage
        );

        await loadBatches();
    };

    // --------------------------------------------------
    // FILE SELECTION
    // --------------------------------------------------

    const handleFileChange = event => {
        const selectedFiles = Array.from(
            event.target.files || []
        );

        setMessage("");
        setError("");

        const invalidFile = selectedFiles.find(file => {
            const extension = file.name
                .substring(file.name.lastIndexOf("."))
                .toLowerCase();

            return !SUPPORTED_EXTENSIONS.includes(extension);
        });

        if (invalidFile) {
            setFiles([]);
            event.target.value = "";

            setError(
                `Unsupported file format: ${invalidFile.name}`
            );

            return;
        }

        setFiles(selectedFiles);
    };

    // --------------------------------------------------
    // UPLOAD DOCUMENTS
    // --------------------------------------------------

    const handleUpload = async event => {
        event.preventDefault();

        setMessage("");
        setError("");

        if (files.length === 0) {
            setError("Please select at least one document.");
            return;
        }

        setUploading(true);

        try {
            const formData = new FormData();

            files.forEach(file => {
                formData.append("files", file);
            });

            const result = await apiRequest(
                "/api/policy-import/upload",
                {
                    method: "POST",
                    body: formData
                }
            );

            const batchReference =
                result.data?.batchReference || "";

            setMessage(
                `Documents uploaded and processed. Batch reference: ${batchReference}`
            );

            setFiles([]);

            // Reset selected file input.
            event.target.reset();

            // Clear old staging selection.
            setSelectedBatch(null);
            setStagingRecords([]);
            setStagingTotal(0);
            setEditingRecord(null);

            // Show first page of batches.
            setBatchPage(1);
            setRefreshKey(value => value + 1);
        } catch (err) {
            setError(err.message);
        } finally {
            setUploading(false);
        }
    };

    // --------------------------------------------------
    // SELECT BATCH
    // --------------------------------------------------

    const handleSelectBatch = async batch => {
        setError("");
        setMessage("");
        setEditingRecord(null);

        setSelectedBatch({
            ...batch,
            batchId: batch.batchId,
            batchReference: batch.batchReference,
            batchStatus: batch.batchStatus
        });

        setStagingRecords([]);
        setStagingTotal(0);
        setStagingPage(1);

        await loadStaging(batch.batchId, 1);
    };

    // --------------------------------------------------
    // EDIT POLICY RECORD
    // --------------------------------------------------

    const handleEdit = record => {
        setEditingRecord(record);

        setEditForm({
            policyNumber: record.policyNumber || "",
            customerCode: record.customerCode || "",
            customerName: record.customerName || "",
            insuranceCompany: record.insuranceCompany || "",
            policyType: record.policyType || "",
            policyStartDate: getDateInputValue(
                record.policyStartDate
            ),
            policyEndDate: getDateInputValue(
                record.policyEndDate
            ),
            premiumAmount: record.premiumAmount ?? "",
            sumInsured: record.sumInsured ?? "",
            policyStatus: record.policyStatus || ""
        });

        setMessage("");
        setError("");
    };

    const handleFormChange = event => {
        const { name, value } = event.target;

        setEditForm(current => ({
            ...current,
            [name]: value
        }));
    };

    // --------------------------------------------------
    // SAVE AND REVALIDATE
    // --------------------------------------------------

    const handleSaveRecord = async event => {
        event.preventDefault();

        if (!selectedBatch || !editingRecord) return;

        setSaving(true);
        setError("");
        setMessage("");

        try {
            const payload = {
                policyNumber: editForm.policyNumber.trim(),
                customerCode: editForm.customerCode.trim(),
                customerName: editForm.customerName.trim(),
                insuranceCompany: editForm.insuranceCompany.trim(),
                policyType: editForm.policyType.trim(),

                policyStartDate:
                    editForm.policyStartDate || null,

                policyEndDate:
                    editForm.policyEndDate || null,

                premiumAmount:
                    editForm.premiumAmount === ""
                        ? null
                        : Number(editForm.premiumAmount),

                sumInsured:
                    editForm.sumInsured === ""
                        ? null
                        : Number(editForm.sumInsured),

                policyStatus: editForm.policyStatus.trim()
            };

            const result = await apiRequest(
                `/api/policy-review/batches/${selectedBatch.batchId}/staging/${editingRecord.stagingId}`,
                {
                    method: "PUT",
                    headers: {
                        "Content-Type": "application/json"
                    },
                    body: JSON.stringify(payload)
                }
            );

            setMessage(
                result.message ||
                "Policy record updated and revalidated."
            );

            setEditingRecord(null);

            await loadStaging(
                selectedBatch.batchId,
                stagingPage
            );

            // Refresh database batch totals after edit.
            await loadBatches();
        } catch (err) {
            setError(err.message);
        } finally {
            setSaving(false);
        }
    };

    // --------------------------------------------------
    // BATCH SUBMISSION ELIGIBILITY
    // --------------------------------------------------

    const canEdit =
        String(selectedBatch?.batchStatus || "").toLowerCase()
        === "review";

    // Use database batch totals, not just the current staging page.
    const batchValid =
        !!selectedBatch &&
        Number(selectedBatch.totalDocuments) > 0 &&
        Number(selectedBatch.totalExtracted) ===
            Number(selectedBatch.totalDocuments) &&
        Number(selectedBatch.totalValid) ===
            Number(selectedBatch.totalExtracted) &&
        Number(selectedBatch.totalInvalid) === 0;

    // --------------------------------------------------
    // SUBMIT FOR CHECKER APPROVAL
    // --------------------------------------------------

    const handleSubmitBatch = async () => {
        if (!selectedBatch?.batchId) return;

        if (!batchValid) {
            setError(
                "Submission is not allowed. Please ensure all documents are processed and all policy records are valid."
            );

            return;
        }

        const confirmed = window.confirm(
            "Are you sure you want to submit this batch for checker approval? You will not be able to edit it after submission."
        );

        if (!confirmed) return;

        setSubmitting(true);
        setError("");
        setMessage("");

        try {
            const result = await apiRequest(
                `/api/policy-review/batches/${selectedBatch.batchId}/submit`,
                {
                    method: "POST"
                }
            );

            setMessage(
                result.message ||
                "Policy batch submitted successfully for checker approval."
            );

            setSelectedBatch(current => ({
                ...current,
                batchStatus: "Submitted"
            }));

            setEditingRecord(null);

            await loadStaging(
                selectedBatch.batchId,
                stagingPage
            );

            await loadBatches();
        } catch (err) {
            setError(err.message);
        } finally {
            setSubmitting(false);
        }
    };

    // --------------------------------------------------
    // PAGINATION
    // --------------------------------------------------

    const totalBatchPages = Math.max(
        1,
        Math.ceil(batchTotal / PAGE_SIZE)
    );

    const totalStagingPages = Math.max(
        1,
        Math.ceil(stagingTotal / PAGE_SIZE)
    );

    const handleBatchPageChange = page => {
        setBatchPage(page);
    };

    const handleStagingPageChange = page => {
        setStagingPage(page);

        if (selectedBatch?.batchId) {
            loadStaging(
                selectedBatch.batchId,
                page
            );
        }
    };

    // --------------------------------------------------
    // UI
    // --------------------------------------------------

    return (
        <div className="policy-page">

            {/* PAGE HEADER */}

            <div className="policy-page-header">
                <div>
                    <h1>Policy Import</h1>
                    <p>
                        Upload, extract, review and submit policy documents.
                    </p>
                </div>

                <button
                    type="button"
                    className="policy-secondary-btn"
                    onClick={() => {
                        setError("");
                        setRefreshKey(value => value + 1);

                        if (selectedBatch?.batchId) {
                            refreshSelectedBatch();
                        }
                    }}
                    disabled={loadingBatches || loadingStaging}
                >
                    ↻ Refresh
                </button>
            </div>

            {/* SUCCESS MESSAGE */}

            {message && (
                <div
                    className="policy-alert policy-alert-success"
                    role="status"
                >
                    {message}
                </div>
            )}

            {/* ERROR MESSAGE */}

            {error && (
                <div
                    className="policy-alert policy-alert-error"
                    role="alert"
                >
                    {error}
                </div>
            )}

            {/* DOCUMENT UPLOAD */}

            <section className="policy-card">

                <div className="policy-section-heading">
                    <div>
                        <h2>Upload Policy Documents</h2>

                        <p>
                            Supported formats: PDF, JPG, JPEG, PNG,
                            TIFF, XLSX and XLSM.
                        </p>
                    </div>
                </div>

                <form onSubmit={handleUpload}>

                    <div className="policy-upload-area">

                        <div className="policy-upload-icon">
                            ⇧
                        </div>

                        <label
                            htmlFor="policyFiles"
                            className="policy-file-label"
                        >
                            Select Documents
                        </label>

                        <input
                            id="policyFiles"
                            type="file"
                            multiple
                            accept=".pdf,.jpg,.jpeg,.png,.tif,.tiff,.xlsx,.xlsm"
                            onChange={handleFileChange}
                            disabled={uploading}
                        />

                        <p>
                            Select multiple policy documents for one import batch.
                        </p>

                    </div>

                    {files.length > 0 && (
                        <div className="policy-selected-files">

                            <h4>
                                Selected Files ({files.length})
                            </h4>

                            {files.map((file, index) => (
                                <div
                                    className="policy-file-item"
                                    key={`${file.name}-${index}`}
                                >
                                    <span>{file.name}</span>

                                    <span>
                                        {(file.size / 1024 / 1024).toFixed(2)} MB
                                    </span>
                                </div>
                            ))}

                            <button
                                type="button"
                                className="policy-text-btn"
                                onClick={() => setFiles([])}
                                disabled={uploading}
                            >
                                Clear Selection
                            </button>

                        </div>
                    )}

                    <div className="policy-action-row">

                        <button
                            type="submit"
                            className="policy-primary-btn"
                            disabled={uploading || files.length === 0}
                        >
                            {uploading
                                ? "Uploading and Processing..."
                                : "Upload and Process"}
                        </button>

                    </div>

                </form>
            </section>

            {/* IMPORT BATCH LIST */}

            <section className="policy-card">

                <div className="policy-section-heading">

                    <div>
                        <h2>Import Batches</h2>

                        <p>
                            Batches uploaded by the logged-in maker.
                        </p>
                    </div>

                    <span className="policy-count">
                        Total: {batchTotal}
                    </span>

                </div>

                {loadingBatches ? (
                    <div className="policy-loading">
                        Loading batches...
                    </div>
                ) : batches.length === 0 ? (
                    <div className="policy-empty">
                        No policy import batches found.
                    </div>
                ) : (
                    <>
                        <div className="policy-table-wrapper">
     {/* <div className="table-responsive"> */}
                            <table className="policy-table">

                                <thead>
                                    <tr>
                                        <th>Batch Reference</th>
                                        <th>Uploaded On</th>
                                        <th>Documents</th>
                                        <th>Extracted</th>
                                        <th>Valid</th>
                                        <th>Invalid</th>
                                        <th>Status</th>
                                        <th>Action</th>
                                    </tr>
                                </thead>

                                <tbody>

                                    {batches.map(batch => (
                                        <tr key={batch.batchId}>

                                            <td>
                                                <strong>
                                                    {batch.batchReference}
                                                </strong>
                                            </td>

                                            <td>
                                                {formatDate(batch.uploadedOn)}
                                            </td>

                                            <td>
                                                {batch.totalDocuments}
                                            </td>

                                            <td>
                                                {batch.totalExtracted}
                                            </td>

                                            <td className="policy-valid-text">
                                                {batch.totalValid}
                                            </td>

                                            <td className="policy-invalid-text">
                                                {batch.totalInvalid}
                                            </td>

                                            <td>
                                                <StatusBadge
                                                    status={batch.batchStatus}
                                                />
                                            </td>

                                            <td>
                                                <button
                                                    type="button"
                                                    className="policy-small-btn"
                                                    onClick={() =>
                                                        handleSelectBatch(batch)
                                                    }
                                                >
                                                    View
                                                </button>
                                            </td>

                                        </tr>
                                    ))}

                                </tbody>

                            </table>

                        </div>

                        <Pagination
                            page={batchPage}
                            totalPages={totalBatchPages}
                            onChange={handleBatchPageChange}
                        />
                    </>
                )}

            </section>

            {/* POLICY STAGING RECORDS */}

            {selectedBatch && (
                <section className="policy-card">

                    <div className="policy-section-heading policy-review-heading">

                        <div>
                            <h2>Policy Staging Records</h2>

                            <p>
                                Batch:{" "}
                                <strong>
                                    {selectedBatch.batchReference}
                                </strong>
                            </p>
                        </div>

                        <StatusBadge
                            status={selectedBatch.batchStatus}
                        />

                    </div>

                    {/* BATCH SUMMARY */}

                    <div className="policy-review-summary">

                        <span>
                            Total Documents:{" "}
                            <strong>
                                {selectedBatch.totalDocuments ?? "-"}
                            </strong>
                        </span>

                        <span>
                            Extracted:{" "}
                            <strong>
                                {selectedBatch.totalExtracted ?? "-"}
                            </strong>
                        </span>

                        <span>
                            Valid:{" "}
                            <strong>
                                {selectedBatch.totalValid ?? "-"}
                            </strong>
                        </span>

                        <span>
                            Invalid:{" "}
                            <strong>
                                {selectedBatch.totalInvalid ?? "-"}
                            </strong>
                        </span>

                    </div>

                    {loadingStaging ? (
                        <div className="policy-loading">
                            Loading policy records...
                        </div>
                    ) : stagingRecords.length === 0 ? (
                        <div className="policy-empty">
                            No staging records found for this batch.
                        </div>
                    ) : (
                        <>

                            <div className="policy-table-wrapper">

                                <table className="policy-table policy-staging-table">

                                    <thead>
                                        <tr>
                                            <th>Policy Number</th>
                                            <th>Customer</th>
                                            <th>Insurance Company</th>
                                            <th>Policy Type</th>
                                            <th>Start Date</th>
                                            <th>End Date</th>
                                            <th>Premium</th>
                                            <th>Validation</th>
                                            <th>Review</th>
                                            <th>Action</th>
                                        </tr>
                                    </thead>

                                    <tbody>

                                        {stagingRecords.map(record => (
                                            <tr key={record.stagingId}>

                                                <td>
                                                    {record.policyNumber || "-"}
                                                </td>

                                                <td>
                                                    {record.customerName || "-"}

                                                    <small>
                                                        {record.customerCode || ""}
                                                    </small>
                                                </td>

                                                <td>
                                                    {record.insuranceCompany || "-"}
                                                </td>

                                                <td>
                                                    {record.policyType || "-"}
                                                </td>

                                                <td>
                                                    {formatDate(record.policyStartDate)}
                                                </td>

                                                <td>
                                                    {formatDate(record.policyEndDate)}
                                                </td>

                                                <td>
                                                    {formatAmount(record.premiumAmount)}
                                                </td>

                                                <td>
                                                    <StatusBadge
                                                        status={record.validationStatus}
                                                    />

                                                    {record.validationRemarks && (
                                                        <small className="policy-validation-remarks">
                                                            {record.validationRemarks}
                                                        </small>
                                                    )}
                                                </td>

                                                <td>
                                                    {record.reviewStatus || "-"}
                                                </td>

                                                <td>
                                                    {canEdit && (
                                                        <button
                                                            type="button"
                                                            className="policy-small-btn"
                                                            onClick={() =>
                                                                handleEdit(record)
                                                            }
                                                        >
                                                            Edit
                                                        </button>
                                                    )}
                                                </td>

                                            </tr>
                                        ))}

                                    </tbody>

                                </table>

                            </div>

                            <Pagination
                                page={stagingPage}
                                totalPages={totalStagingPages}
                                onChange={handleStagingPageChange}
                            />

                        </>
                    )}

                    {/* SUBMIT BUTTON */}

                    {canEdit && (
                        <div className="policy-submit-area">

                            <div>
                                <strong>
                                    Ready for checker submission?
                                </strong>

                                <p>
                                    All documents must be processed and all
                                    policy records must be valid.
                                </p>
                            </div>

                            <button
                                type="button"
                                className="policy-primary-btn"
                                disabled={
                                    submitting ||
                                    !batchValid ||
                                    loadingStaging
                                }
                                onClick={handleSubmitBatch}
                            >
                                {submitting
                                    ? "Submitting..."
                                    : "Submit for Approval"}
                            </button>

                        </div>
                    )}

                    {!canEdit && (
                        <div className="policy-readonly-note">
                            This batch is no longer editable.
                        </div>
                    )}

                </section>
            )}

            {/* EDIT POLICY MODAL */}

            {editingRecord && (
                <div className="policy-modal-overlay">

                    <div className="policy-modal">

                        <div className="policy-modal-header">

                            <div>
                                <h2>Edit Policy Details</h2>

                                <p>
                                    Staging ID: {editingRecord.stagingId}
                                </p>
                            </div>

                            <button
                                type="button"
                                className="policy-modal-close"
                                onClick={() => setEditingRecord(null)}
                                disabled={saving}
                            >
                                ×
                            </button>

                        </div>

                        <form onSubmit={handleSaveRecord}>

                            <div className="policy-form-grid">

                                <FormField
                                    label="Policy Number"
                                    name="policyNumber"
                                    value={editForm.policyNumber}
                                    onChange={handleFormChange}
                                    required
                                    maxLength={50}
                                />

                                <FormField
                                    label="Customer Code"
                                    name="customerCode"
                                    value={editForm.customerCode}
                                    onChange={handleFormChange}
                                    required
                                    maxLength={30}
                                />

                                <FormField
                                    label="Customer Name"
                                    name="customerName"
                                    value={editForm.customerName}
                                    onChange={handleFormChange}
                                    required
                                    maxLength={150}
                                />

                                <FormField
                                    label="Insurance Company"
                                    name="insuranceCompany"
                                    value={editForm.insuranceCompany}
                                    onChange={handleFormChange}
                                    required
                                    maxLength={150}
                                />

                                <FormField
                                    label="Policy Type"
                                    name="policyType"
                                    value={editForm.policyType}
                                    onChange={handleFormChange}
                                    required
                                    maxLength={100}
                                />

                                <FormField
                                    label="Policy Status"
                                    name="policyStatus"
                                    value={editForm.policyStatus}
                                    onChange={handleFormChange}
                                    required
                                    maxLength={30}
                                />

                                <FormField
                                    label="Policy Start Date"
                                    name="policyStartDate"
                                    type="date"
                                    value={editForm.policyStartDate}
                                    onChange={handleFormChange}
                                    required
                                />

                                <FormField
                                    label="Policy End Date"
                                    name="policyEndDate"
                                    type="date"
                                    value={editForm.policyEndDate}
                                    onChange={handleFormChange}
                                    required
                                />

                                <FormField
                                    label="Premium Amount"
                                    name="premiumAmount"
                                    type="number"
                                    value={editForm.premiumAmount}
                                    onChange={handleFormChange}
                                    min="0"
                                    step="0.01"
                                    required
                                />

                                <FormField
                                    label="Sum Insured"
                                    name="sumInsured"
                                    type="number"
                                    value={editForm.sumInsured}
                                    onChange={handleFormChange}
                                    min="0"
                                    step="0.01"
                                    required
                                />

                            </div>

                            <div className="policy-modal-actions">

                                <button
                                    type="button"
                                    className="policy-secondary-btn"
                                    onClick={() => setEditingRecord(null)}
                                    disabled={saving}
                                >
                                    Cancel
                                </button>

                                <button
                                    type="submit"
                                    className="policy-primary-btn"
                                    disabled={saving}
                                >
                                    {saving
                                        ? "Saving..."
                                        : "Save and Revalidate"}
                                </button>

                            </div>

                        </form>

                    </div>

                </div>
            )}

        </div>
    );
}

// --------------------------------------------------
// REUSABLE FORM FIELD
// --------------------------------------------------

function FormField({
    label,
    name,
    value,
    onChange,
    type = "text",
    ...props
}) {
    return (
        <div className="policy-form-field">

            <label htmlFor={name}>
                {label}
            </label>

            <input
                id={name}
                name={name}
                type={type}
                value={value}
                onChange={onChange}
                {...props}
            />

        </div>
    );
}

// --------------------------------------------------
// STATUS BADGE
// --------------------------------------------------

function StatusBadge({ status }) {
    const normalized = String(status || "").toLowerCase();

    let className = "policy-status-default";

    if (
        ["valid", "approved", "processed"].includes(normalized)
    ) {
        className = "policy-status-success";
    } else if (
        ["invalid", "rejected", "failed"].includes(normalized)
    ) {
        className = "policy-status-danger";
    } else if (
        ["submitted", "review"].includes(normalized)
    ) {
        className = "policy-status-warning";
    }

    return (
        <span className={`policy-status ${className}`}>
            {status || "Unknown"}
        </span>
    );
}

// --------------------------------------------------
// REUSABLE PAGINATION
// --------------------------------------------------

function Pagination({
    page,
    totalPages,
    onChange
}) {
    return (
        <div className="policy-pagination">

            <button
                type="button"
                className="policy-secondary-btn"
                disabled={page <= 1}
                onClick={() => onChange(page - 1)}
            >
                Previous
            </button>

            <span>
                Page {page} of {totalPages}
            </span>

            <button
                type="button"
                className="policy-secondary-btn"
                disabled={page >= totalPages}
                onClick={() => onChange(page + 1)}
            >
                Next
            </button>

        </div>
    );
}
