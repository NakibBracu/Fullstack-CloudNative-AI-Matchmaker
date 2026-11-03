# 1. Install Git and essential background utilities
apt update
apt install -y git curl wget unzip nano

# 2. Download and run Docker's official automated installation script
curl -fsSL https://get.docker.com -o get-docker.sh
sh get-docker.sh

# 3. Enable the Docker service so it automatically starts if the server ever reboots
systemctl enable docker
systemctl start docker

# 4. Verify the installation
docker --version
docker compose version