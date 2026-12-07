
import api from "../../api/api";

const customerTicketService = {
  async getMyTickets() {
    const response = await api.get("/customer/tickets");
    return response.data;
  },

  async getMyTicket(ticketId) {
    const response = await api.get(`/customer/tickets/${ticketId}`);
    return response.data;
  },
};

export default customerTicketService;
