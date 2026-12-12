pub struct UserAccount {
    pub id: u32,
    pub username: String,
}

pub trait Processable {
    fn process(&self) -> String;
}
