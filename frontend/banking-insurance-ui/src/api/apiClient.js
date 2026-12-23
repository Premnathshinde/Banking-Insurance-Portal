
const API_BASE_URL = "";

// These endpoints can legitimately return 401.
const AUTH_ENDPOINTS_WITH_EXPECTED_401 = new Set([
    "/api/auth/login",
    "/api/auth/verify-two-factor",
    "/api/auth/two-factor-options",
    "/api/auth/logout",
    "/api/auth/me"
]);

// Prevent repeated session-expired events.
let sessionExpiryHandled = false;

export async function apiFetch(path, options = {}) {

    // Validate API path.
    if (!path || typeof path !== "string") {
        throw new Error("API path is required.");
    }

    // Only relative API paths are permitted.
    if (!path.startsWith("/") || path.startsWith("//")) {
        throw new Error("Only relative API paths are allowed.");
    }

    const endpoint = path.split("?")[0];

    // Prepare headers safely.
    const headers = new Headers(options.headers || {});

    if (!headers.has("Accept")) {
        headers.set("Accept", "application/json");
    }

    // Handle FormData correctly.
    // Browser generates the multipart boundary automatically.
    const isFormData =
        typeof FormData !== "undefined" &&
        options.body instanceof FormData;

    if (isFormData) {
        headers.delete("Content-Type");
    }

    let response;

    try {
        response = await fetch(`${API_BASE_URL}${path}`, {
            ...options,
            headers,
            credentials: "include"
        });
    }
    catch (error) {
        // Preserve intentional request cancellation.
        if (error.name === "AbortError") {
            throw error;
        }

        console.error("API connection failed:", error);

        throw new Error(
            "Unable to connect to the API. Please check backend availability and network configuration."
        );
    }

    // Handle expired authenticated sessions.
    if (
        response.status === 401 &&
        !AUTH_ENDPOINTS_WITH_EXPECTED_401.has(endpoint)
    ) {
        if (!sessionExpiryHandled) {
            sessionExpiryHandled = true;

            window.dispatchEvent(
                new Event("auth:session-expired")
            );
        }
    }

    // Reset the guard after successful authentication.
    if (
        response.ok &&
        (
            endpoint === "/api/auth/login" ||
            endpoint === "/api/auth/verify-two-factor"
        )
    ) {
        sessionExpiryHandled = false;
    }

    return response;
}



// const API_BASE = import.meta.env.VITE_API_BASE_URL;

// let sessionExpiryHandled = false;

// const AUTH_ENDPOINTS_WITH_EXPECTED_401 = new Set([
//   "/api/auth/login",
//   "/api/auth/verify-two-factor",
//   "/api/auth/two-factor-options",
//   "/api/auth/logout",
//   "/api/auth/me",
// ]);

// export async function apiFetch(path, options = {}) {
//   if (!API_BASE) {
//     throw new Error("VITE_API_BASE_URL is not configured.");
//   }

//   const endpoint = path.split("?")[0];

//   const response = await fetch(`${API_BASE}${path}`, {
//     ...options,
//     credentials: "include",
//     headers: {
//       Accept: "application/json",
//       ...options.headers,
//     },
//   });

//   // A 401 from these authentication endpoints is expected
//   // and should not automatically expire the application session.
//   if (
//     response.status === 401 &&
//     !AUTH_ENDPOINTS_WITH_EXPECTED_401.has(endpoint)
//   ) {
//     if (!sessionExpiryHandled) {
//       sessionExpiryHandled = true;

//       // Notify the React application.
//       window.dispatchEvent(
//         new Event("auth:session-expired")
//       );
//     }

//     throw new Error(
//       "Your session has expired. Please sign in again."
//     );
//   }

//   // Reset the session-expiry guard after successful authentication.
//   if (
//     response.ok &&
//     (
//       endpoint === "/api/auth/login" ||
//       endpoint === "/api/auth/verify-two-factor"
//     )
//   ) {
//     sessionExpiryHandled = false;
//   }

//   return response;
// }

// export { API_BASE };
