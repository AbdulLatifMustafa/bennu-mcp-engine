class UserData:
    def __init__(self, user_id: int, username: str):
        self.user_id: int = user_id
        self.username: str = username

def get_default_user() -> UserData:
    return UserData(1, "default")
