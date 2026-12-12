import os

global_config = "PRODUCTION"

class UserProcessor:
    def __init__(self, db_conn):
        self.db_conn = db_conn

    def process_request(self, user_input: str) -> dict:
        local_data = user_input
        def sanitize(val):
            nested_val = val.strip()
            return nested_val

        clean_input = sanitize(local_data)
        query = f"SELECT * FROM users WHERE name = '{clean_input}'"
        result = self.db_conn.execute(query)
        return {"data": result}
