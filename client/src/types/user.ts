export type User = {
    //Here if we check userdto all the properties are pascal case but when Api resonse come back as json it is camel case that's why we are using camel case here
id:string;
displayName:string;
email:string;
token:string;
imageUrl?:string;
roles:string[];
twoFactorEnabled: boolean;
isVideoCallEnabled: boolean;
};

export type LoginCreds = {
    email:string;
    password:string;
};

export type RegisterCreds = {
    displayName:string;
    email:string;
    password:string;
    gender:string;
    city:string;
    country:string;
    dateOfBirth:string;
};