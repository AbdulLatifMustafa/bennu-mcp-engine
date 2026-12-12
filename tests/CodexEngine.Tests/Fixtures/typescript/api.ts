export interface UserRequest {
    id: number;
    username: string;
    role: "admin" | "user";
}

export class ApiClient {
    private baseUrl: string;

    constructor(url: string) {
        this.baseUrl = url;
    }

    public async submitData(payload: UserRequest): Promise<Response> {
        const url = `${this.baseUrl}/api/users`;
        return await fetch(url, {
            method: "POST",
            headers: { "Content-Type": "application/json" },
            body: JSON.stringify(payload)
        });
    }
}
