
import axios from "axios";

const api = axios.create({
  baseURL: import.meta.env.VITE_API_BASE_URL || "/api",
  headers: {
    "Content-Type": "application/json",
  },
});

// Attach the access token belonging to this browser tab.
api.interceptors.request.use((config) => {
  const accessToken = sessionStorage.getItem(
    "qless_access_token"
  );

  if (accessToken) {
    config.headers.Authorization = `Bearer ${accessToken}`;
  }

  return config;
});

export default api;
