import { ref, type Ref } from "vue";
import { API_CONFIG } from "@/constants";
import type { AsyncState, ApiError } from "@/types";

// The file name of a Content-Disposition header: filename* (RFC 5987, UTF-8) first, then filename
export function fileNameFromDisposition(header: string | null): string | null {
  if (!header) return null;
  const encoded = /filename\*\s*=\s*UTF-8''([^;]+)/i.exec(header);
  if (encoded) {
    try {
      return decodeURIComponent(encoded[1].trim());
    } catch {
      // Fall through to filename
    }
  }
  const plain = /filename\s*=\s*("([^"]*)"|[^;]+)/i.exec(header);
  return plain ? (plain[2] ?? plain[1]).trim() : null;
}

// Fetch wrapper that handles 401 responses by redirecting to login
async function fetchWithAuth(
  input: RequestInfo | URL,
  init?: RequestInit
): Promise<Response> {
  const response = await fetch(input, init);

  // Redirect to login if unauthorized, coming back to this page afterwards
  if (response.status === 401) {
    const returnUrl = window.location.pathname + window.location.search;
    window.location.href = `/login?returnUrl=${encodeURIComponent(returnUrl)}`;
    throw new Error("Unauthorized - redirecting to login");
  }

  return response;
}

export function useAsyncData<T>() {
  const state = ref<AsyncState<T>>({
    data: null,
    loading: false,
    error: null,
  }) as Ref<AsyncState<T>>;

  const execute = async (
    asyncFn: () => Promise<T>,
    onSuccess?: (data: T) => void,
    onError?: (error: ApiError) => void
  ) => {
    state.value.loading = true;
    state.value.error = null;

    try {
      const result = await asyncFn();
      state.value.data = result;
      onSuccess?.(result);
    } catch (error) {
      const apiError: ApiError = {
        message:
          error instanceof Error ? error.message : "An unknown error occurred",
        code: "UNKNOWN_ERROR",
      };
      state.value.error = apiError.message;
      onError?.(apiError);
      console.error("Async operation failed:", error);
    } finally {
      state.value.loading = false;
    }
  };

  const reset = () => {
    state.value = {
      data: null,
      loading: false,
      error: null,
    };
  };

  return {
    state,
    execute,
    reset,
    // Computed helpers
    isLoading: () => state.value.loading,
    hasError: () => !!state.value.error,
    hasData: () => !!state.value.data,
  };
}

// Specific API fetchers
export function useApiClient() {
  const fetchGroups = async () => {
    const response = await fetchWithAuth(
      `${API_CONFIG.BASE_URL}${API_CONFIG.ENDPOINTS.TREE}`
    );
    if (!response.ok) {
      throw new Error(`Failed to fetch groups: ${response.statusText}`);
    }
    return response.json();
  };

  const fetchGroupMembers = async (groupId: number | string) => {
    const response = await fetchWithAuth(
      `${API_CONFIG.BASE_URL}${API_CONFIG.ENDPOINTS.PERSONS}?group_id=${groupId}`
    );
    if (!response.ok) {
      throw new Error(`Failed to fetch group members: ${response.statusText}`);
    }
    return response.json();
  };

  const fetchTitles = async (): Promise<string[]> => {
    const response = await fetchWithAuth(
      `${API_CONFIG.BASE_URL}${API_CONFIG.ENDPOINTS.TITLES}`
    );
    if (!response.ok) {
      throw new Error(`Failed to fetch titles: ${response.statusText}`);
    }
    return response.json();
  };

  const fetchPersonsWithTitle = async (title: string) => {
    const response = await fetchWithAuth(
      `${API_CONFIG.BASE_URL}${API_CONFIG.ENDPOINTS.TITLES}/${encodeURIComponent(title)}/persons`
    );
    if (!response.ok) {
      throw new Error(`Failed to fetch persons with title: ${response.statusText}`);
    }
    return response.json();
  };

  const searchPersons = async (query: string) => {
    const response = await fetchWithAuth(
      `${API_CONFIG.BASE_URL}/persons/search?q=${encodeURIComponent(query)}`
    );
    if (!response.ok) {
      throw new Error(`Failed to search persons: ${response.statusText}`);
    }
    return response.json();
  };

  const addGroupMember = async (
    groupId: number | string,
    personUid: string
  ) => {
    const response = await fetchWithAuth(
      `${API_CONFIG.BASE_URL}/group-membership`,
      {
        method: "POST",
        headers: {
          "Content-Type": "application/json",
        },
        body: JSON.stringify({
          group_id: groupId,
          person_uid: personUid,
        }),
      }
    );
    if (!response.ok) {
      throw new Error(`Failed to add group member: ${response.statusText}`);
    }
    return response.json();
  };

  const removeGroupMember = async (
    groupId: number | string,
    personUid: string
  ) => {
    const response = await fetchWithAuth(
      `${API_CONFIG.BASE_URL}/group-membership`,
      {
        method: "DELETE",
        headers: {
          "Content-Type": "application/json",
        },
        body: JSON.stringify({
          group_id: groupId,
          person_uid: personUid,
        }),
      }
    );
    if (!response.ok) {
      throw new Error(`Failed to remove group member: ${response.statusText}`);
    }
    return response.json();
  };

  const updateMemberTitle = async (
    groupId: number | string,
    personUid: string,
    title: string
  ) => {
    const response = await fetchWithAuth(
      `${API_CONFIG.BASE_URL}/group-membership`,
      {
        method: "PUT",
        headers: {
          "Content-Type": "application/json",
        },
        body: JSON.stringify({
          group_id: groupId,
          person_uid: personUid,
          title,
        }),
      }
    );
    if (!response.ok) {
      throw new Error(`Failed to update member title: ${response.statusText}`);
    }
    return response.json();
  };

  const updateMemberLink = async (
    groupId: number | string,
    personUid: string,
    link: string
  ) => {
    const response = await fetchWithAuth(
      `${API_CONFIG.BASE_URL}/group-membership`,
      {
        method: "PUT",
        headers: {
          "Content-Type": "application/json",
        },
        body: JSON.stringify({
          group_id: groupId,
          person_uid: personUid,
          link,
        }),
      }
    );
    if (!response.ok) {
      throw new Error(`Failed to update member link: ${response.statusText}`);
    }
    return response.json();
  };

  const updateGroupSortOrder = async (
    updates: { group_id: number | string; sort_order: number }[]
  ) => {
    const response = await fetchWithAuth(
      `${API_CONFIG.BASE_URL}${API_CONFIG.ENDPOINTS.GROUP_SORT_ORDER}`,
      {
        method: "PUT",
        headers: {
          "Content-Type": "application/json",
        },
        body: JSON.stringify({ updates }),
      }
    );
    if (!response.ok) {
      throw new Error(`Failed to update group order: ${response.statusText}`);
    }
    return response.json();
  };

  const getPersonGroups = async (personUid: string) => {
    const response = await fetchWithAuth(
      `${API_CONFIG.BASE_URL}/persons/${personUid}/groups`
    );
    if (!response.ok) {
      throw new Error(`Failed to fetch person groups: ${response.statusText}`);
    }
    return response.json();
  };

  // Downloads the group and its descendants as an Excel file (admins only), named as the server says
  const exportGroupTree = async (groupId: number | string, fallbackName: string) => {
    const response = await fetchWithAuth(
      `${API_CONFIG.BASE_URL}/groups/${groupId}/export`
    );
    if (!response.ok) {
      throw new Error(`Failed to export group: ${response.statusText}`);
    }
    const blob = await response.blob();
    const url = URL.createObjectURL(blob);
    const link = document.createElement("a");
    link.href = url;
    link.download =
      fileNameFromDisposition(response.headers.get("Content-Disposition")) ??
      `${fallbackName}.xlsx`;
    document.body.appendChild(link);
    link.click();
    link.remove();
    // Later, not right away: some browsers start the download after click() returns
    setTimeout(() => URL.revokeObjectURL(url), 60_000);
  };

  return {
    exportGroupTree,
    fetchGroups,
    fetchGroupMembers,
    fetchTitles,
    fetchPersonsWithTitle,
    searchPersons,
    addGroupMember,
    removeGroupMember,
    updateMemberTitle,
    updateMemberLink,
    updateGroupSortOrder,
    getPersonGroups,
  };
}
