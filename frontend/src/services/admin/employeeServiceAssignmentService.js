
import api from "../../api/api";

const employeeServiceAssignmentService = {
  async getEmployees() {
    const response = await api.get("/admin/employees");
    return response.data;
  },

  async getServices() {
    const response = await api.get("/admin/services");
    return response.data;
  },

  async getEmployeeServices(employeeId) {
    const response = await api.get(
      `/admin/employees/${employeeId}/services`
    );
    return response.data;
  },

  async assignService(employeeId, serviceId) {
    const response = await api.post(
      `/admin/employees/${employeeId}/services`,
      { serviceId }
    );
    return response.data;
  },

  async removeService(employeeId, serviceId) {
    const response = await api.delete(
      `/admin/employees/${employeeId}/services/${serviceId}`
    );
    return response.data;
  },
};

export default employeeServiceAssignmentService;
