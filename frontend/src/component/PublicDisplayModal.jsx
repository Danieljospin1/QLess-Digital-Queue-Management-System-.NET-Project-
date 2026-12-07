
import { useState } from "react";
import { useNavigate } from "react-router-dom";
import api from "../api/api";
import "./PublicDisplayModal.css";

export default function PublicDisplayModal() {
  const navigate = useNavigate();

  const [isOpen, setIsOpen] = useState(false);
  const [organizationId, setOrganizationId] = useState("");
  const [branchId, setBranchId] = useState("");
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState("");

  const closeModal = () => {
    if (loading) return;

    setIsOpen(false);
    setError("");
    setOrganizationId("");
    setBranchId("");
  };

  const handleSubmit = async (event) => {
    event.preventDefault();
    setError("");

    const orgId = Number(organizationId);
    const selectedBranchId = Number(branchId);

    if (
      !Number.isInteger(orgId) ||
      orgId <= 0 ||
      !Number.isInteger(selectedBranchId) ||
      selectedBranchId <= 0
    ) {
      setError("Enter valid positive Organization and Branch IDs.");
      return;
    }

    try {
      setLoading(true);

      const response = await api.get(
        `/organizations/${orgId}/branches`
      );

      const branches = response.data;

      const matchingBranch = branches.find(
        (branch) => branch.branchId === selectedBranchId
      );

      if (!matchingBranch) {
        setError(
          "This branch does not belong to the specified organization, or it is inactive."
        );
        return;
      }

      setIsOpen(false);

      navigate(`/display/${selectedBranchId}`);
    } catch (err) {
      console.error("Branch validation failed:", err);

      if (err.response?.status === 404) {
        setError("Organization or branch was not found.");
      } else {
        setError(
          err.response?.data?.message ||
          "Could not verify these details. Please try again."
        );
      }
    } finally {
      setLoading(false);
    }
  };

  return (
    <>
      <button
        type="button"
        className="public-display-footer-link"
        onClick={() => setIsOpen(true)}
      >
        Branch Queue Display
      </button>

      {isOpen && (
        <div
          className="public-display-modal-overlay"
          onMouseDown={(event) => {
            if (event.target === event.currentTarget) {
              closeModal();
            }
          }}
        >
          <div
            className="public-display-modal"
            role="dialog"
            aria-modal="true"
            aria-labelledby="public-display-modal-title"
          >
            <button
              type="button"
              className="public-display-modal-close"
              onClick={closeModal}
              disabled={loading}
              aria-label="Close modal"
            >
              &times;
            </button>

            <div className="public-display-modal-icon">
              Q
            </div>

            <h2 id="public-display-modal-title">
              Access Branch Queue
            </h2>

            <p className="public-display-modal-description">
              Enter your organization's ID and branch ID to
              view its live queue display.
            </p>

            <form onSubmit={handleSubmit}>
              <div className="public-display-form-group">
                <label htmlFor="organizationId">
                  Organization ID
                </label>

                <input
                  id="organizationId"
                  type="number"
                  min="1"
                  step="1"
                  placeholder="e.g. 1"
                  value={organizationId}
                  onChange={(event) =>
                    setOrganizationId(event.target.value)
                  }
                  required
                />
              </div>

              <div className="public-display-form-group">
                <label htmlFor="branchId">
                  Branch ID
                </label>

                <input
                  id="branchId"
                  type="number"
                  min="1"
                  step="1"
                  placeholder="e.g. 2"
                  value={branchId}
                  onChange={(event) =>
                    setBranchId(event.target.value)
                  }
                  required
                />
              </div>

              {error && (
                <div className="public-display-modal-error">
                  {error}
                </div>
              )}

              <button
                type="submit"
                className="public-display-modal-submit"
                disabled={loading}
              >
                {loading ? "Verifying..." : "View Live Queue"}
              </button>
            </form>

            <span className="public-display-modal-note">
              No account or login is required.
            </span>
          </div>
        </div>
      )}
    </>
  );
}
