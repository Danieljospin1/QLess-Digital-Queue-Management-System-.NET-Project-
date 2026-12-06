import api from "../api/api";

const employeeService = {
  getDashboard: async () => {
    const response = await api.get("/api/employee/dashboard");
    return response.data;
  },

  getCurrentQueue: async () => {
    const response = await api.get("/api/employee/queue/current");
    return response.data;
  },

  startQueue: async () => {
    const response = await api.post("/api/employee/queue/start");
    return response.data;
  },

  pauseQueue: async () => {
    const response = await api.patch("/api/employee/queue/pause");
    return response.data;
  },

  resumeQueue: async () => {
    const response = await api.patch("/api/employee/queue/resume");
    return response.data;
  },

  nextCustomer: async () => {
    const response = await api.post("/api/employee/queue/next");
    return response.data;
  },

  endQueue: async () => {
    const response = await api.patch("/api/employee/queue/end");
    return response.data;
  },
};

export default employeeService;