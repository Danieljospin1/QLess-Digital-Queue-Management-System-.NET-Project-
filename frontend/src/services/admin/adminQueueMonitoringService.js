import api from "../../api/api";

const adminQueueMonitoringService = {
  async getAll(branchId = null) {
    const params = branchId ? { branchId } : {};

    const response = await api.get("/admin/queues", { params });

    return response.data;
  },
};

export default adminQueueMonitoringService;