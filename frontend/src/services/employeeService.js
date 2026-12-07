import api from "../api/api";

const employeeService = {
  getDashboard: async () => {
    const response = await api.get("/employee/dashboard");
    return response.data;
  },

  getCurrentQueue: async () => {
    const response = await api.get("/employee/queue/current");
    return response.data;
  },

  startQueue: async () => {
    const response = await api.post("/employee/queue/start");
    return response.data;
  },

  pauseQueue: async () => {
    const response = await api.patch("/employee/queue/pause");
    return response.data;
  },

  resumeQueue: async () => {
    const response = await api.patch("/employee/queue/resume");
    return response.data;
  },

  nextCustomer: async () => {
    const response = await api.post("/employee/queue/next");
    return response.data;
  },

  endQueue: async () => {
    const response = await api.patch("/employee/queue/end");
    return response.data;
  },

  getProfile: async () => {
    const response = await api.get("/employee/profile");
    return response.data;
  },

  updateProfile: async ({ fullName, phoneNumber }) => {
    const response = await api.put("/employee/profile", {
      fullName,
      phoneNumber: phoneNumber || null,
    });
    return response.data;
  },

  changePassword: async ({ currentPassword, newPassword }) => {
    const response = await api.patch("/employee/profile/password", {
      currentPassword,
      newPassword,
    });
    return response.data;
  },
};

export default employeeService;