
import api from "../../api/api";

const customerQueueService = {
  async getServiceQueues(organizationId, branchId, serviceId) {
    const response = await api.get(
      `/organizations/${organizationId}/branches/${branchId}/services/${serviceId}/queues`
    );

    return response.data;
  },

  async joinQueue(branchId, serviceId, joinMethod) {
    const response = await api.post("/customer/tickets/join", {
      branchId,
      serviceId,
      joinMethod,
    });

    return response.data;
  },
};

export default customerQueueService;
