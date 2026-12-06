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
};

export default employeeService;