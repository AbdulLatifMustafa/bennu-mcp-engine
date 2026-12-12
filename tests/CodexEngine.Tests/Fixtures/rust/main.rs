pub struct UserConfig {
    pub name: String,
    pub active: bool,
}

pub enum UserRole {
    Admin,
    Standard,
}

pub async fn process_user(config: UserConfig) -> Result<(), String> {
    unsafe {
        let ptr = &config as *const UserConfig;
        println!("Pointer: {:?}", ptr);
    }
    Ok(())
}

fn main() {
    let cfg = UserConfig { name: String::from("admin"), active: true };
    let _ = process_user(cfg);
}
